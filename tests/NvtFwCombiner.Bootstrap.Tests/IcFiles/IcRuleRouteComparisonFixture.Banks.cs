// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcRuleRouteComparisonFixture
{
    internal static V2RuntimeReferenceReplacePostbuildPolicy? CreatePlacementPolicy(
        IcExternalInvocation declaration, LegacyCombinerPostbuildProfile profile, int count)
    {
        if (declaration.Placement is null)
        {
            return null;
        }

        LegacyCombinerDiffDlmPolicy policy = profile.DiffDlmPolicy
            ?? throw new InvalidDataException("Declared placed-write has no canonical host DiffDLM policy.");
        return new V2RuntimeReferenceReplacePostbuildPolicy(policy.PolicyId, null, null, null,
            policy.FirmwareConfigBackupAuthority, policy.GetResolvedFirmwareConfigBackupAuthority(count),
            policy.GetExpectedFirmwareConfigBackupStart(count), policy.FirmwareConfigBackupLength,
            CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid,
            CompositionPlanningIssueCodes.ReplaceCtrlRamDynamicDiffDlmInactiveMutation,
            CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementUnexpected);
    }

    internal static CompiledComposition CompileAb(CapabilityRouteIdentity identity, IcRuleSelection rule, int? sourceLength = null)
    {
        BuiltInV2Registration registration = BuiltInV2RegistrationRegistry.FindAbMergeRegistration(identity.IcId, identity.MapVariant)
            ?? BuiltInV2RegistrationRegistry.FindUniqueAbMergeRegistration(identity.IcId)
            ?? throw new InvalidDataException("No exact AB registration.");
        IReadOnlyList<FirmwareImageMap> maps = registration.GetMapVariants(out _, out IReadOnlyList<CompositionIssue> mapIssues);
        if (mapIssues.Count != 0)
        {
            throw new InvalidDataException(string.Join("; ", mapIssues.Select(static issue => issue.Message)));
        }

        // Select by independent declared geometry, never by a source filename
        // or a manufactured map-id suffix. Ambiguous geometry remains blocked.
        FirmwareImageMap[] matches = [.. maps.Where(map => map.CapacityBytes == rule.Layout.Size.Length &&
            rule.Layout.Banks.All(bank => map.Regions.Any(region => region.RegionId == bank.Id && region.Range.Start == bank.Start)))];
        FirmwareImageMap selected = matches is [FirmwareImageMap map] ? map
            : throw new InvalidDataException("AB geometry does not identify exactly one trusted map.");
        TopologySelection? topology = HeadlessRouteSelection.CreateTopologySelection(selected.Applicability.TopologyRequirement, selected.MapId);
        registration.TryCompile(sourceLength ?? selected.CapacityBytes, topology, rule.Plan.UsesInputs,
            sourceLength is { } length ? [new FirmwareArtifactPayload("dp-ab-input", new byte[length])] : [],
            out CompiledComposition? compiled, out IReadOnlyList<CompositionIssue> issues,
            explicitMapId: registration.MapSelectionPrerequisite is null ? null : selected.MapId);
        return compiled is not null && issues.Count == 0 &&
            compiled.V2Details.Provenance.ResolvedMap.ImageMap.MapId == selected.MapId
            ? compiled : throw new InvalidDataException("Existing AB compiler: " + string.Join("; ", issues.Select(static issue => issue.Message)));
    }
}
