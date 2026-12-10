// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Refusal coverage for routes whose DP selection is mandatory.</summary>
public sealed partial class AbMergeRuntimeAdmissionTests
{
    /// <summary>A mandatory DP declaration is refused before empty-selection intermediate compilation.</summary>
    [Fact]
    public async Task MandatoryDpDeclarationRefusesIntermediateAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-intermediate-mandatory-dp");
        CompositionHostServices host = BootstrapTestHost.Services;
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(host,
            "NT51929", WriteInputs(workspace), TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded);
        ActiveSessionSnapshot original = prepared.Snapshot!;
        ResolvedCapability accepted = original.ExactCapability!;
        V2CompiledCompositionDetails details = accepted.CompiledComposition.V2Details;
        CompiledInputSelectionGroup dp = Assert.Single(details.InputContract.SelectionGroups);
        CompiledInputSelectionGroup mandatory = new(
            new InputSelectionGroupDefinition(dp.GroupId, dp.MemberSlotIds, 1, dp.MaximumSelected),
            dp.ApplicableMemberSlotIds, dp.SelectedSlotIds, dp.MaximumSelected);
        CompiledInputContract inputs = new(details.InputContract.Slots, details.InputContract.SpaceBindings, [mandatory]);
        V2CompiledCompositionDetails changedDetails = new(details.ProfileId, details.ProfileVersion, details.ExperienceId,
            details.CompositionKind, details.Provenance, inputs, details.RegionAccessContract, details.OutputNamingRequirement,
            details.IcNumberInputMode, details.AdditionalDeliveries, details.Ab);
        CompiledComposition changed = CompiledComposition.CreateV2RuntimeExecutable(accepted.CompiledComposition.Plan, changedDetails);
        ResolvedCapability capability = new(accepted.Identity, accepted.CapabilityFingerprint, changed,
            accepted.Authoring, accepted.Publication, accepted.Evidence, accepted.MetadataPlan, accepted.ResolutionToken);
        string fingerprint = capability.CompiledComposition.CompilationFingerprint;
        ActiveSessionSnapshot session = new(original.WorkflowId, original.ResolutionToken, original.AuthoringRevision,
            original.SelectedRouteId, original.CapabilityFingerprint, original.ExecutionAdmitted, original.SelectedIc,
            original.SelectedIcCount, original.SelectedMapVariant, original.IcChoices, original.IcCountChoices,
            original.Slots, original.DraftState, original.DraftCapabilityFingerprint,
            [new AuthoringDerivedPublication(AuthoringDerivedResultKind.Inspection, "mandatory-dp-inspection", fingerprint)],
            fingerprint, capability,
            original.InputSlotStatuses.Select(status => status.RebindEquivalentCapability(capability, original.AuthoringRevision)),
            original.InputSelectionReadiness);
        Assert.True(session.HasCurrentInputInspection);
        AbMergeAuthoringExperience authoring = Assert.IsType<AbMergeAuthoringExperience>(host.AbMergeAuthoring);

        CompositionPreRunRefusalException refusal = Assert.Throws<CompositionPreRunRefusalException>(() =>
            authoring.CompileIntermediateCapability(session, out _));

        Assert.Equal("ab-merge.intermediate.dp-required", Assert.Single(refusal.Issues).Code);
    }
}
