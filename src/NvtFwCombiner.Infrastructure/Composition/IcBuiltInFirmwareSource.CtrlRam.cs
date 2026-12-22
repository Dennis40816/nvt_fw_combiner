// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public (VendorFooterReadResult Payload, VendorFooterIntent? Intent) ReadCtrlRamBaseFooter(string icId, ReadOnlySpan<byte> bytes)
    {
        return IcContractProjector.ReadCtrlRamBaseFooter(Catalog.Require(), IcIdentifier.Normalize(icId), bytes);
    }

    public bool HasCtrlRamBranch(LegacyCombinerPostbuildCommandPlan plan)
    {
        return ReadCtrlRamCandidates(plan) is BuiltInFirmwareSourceResult<List<(CapabilityRouteIdentity,
            IcCatalogSelectionDeclaration, IcRuleSelection)>>.Available;
    }

    public BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> ReadCtrlRamRoute(
        LegacyCombinerPostbuildCommandPlan plan, long referenceLength)
    {
        BuiltInFirmwareSourceResult<List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>> result = ReadCtrlRamCandidates(plan);
        if (result is BuiltInFirmwareSourceResult<List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused(refused.Refusal);
        }
        List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)> matches = result.Require();
        (CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)[] candidates =
            BuiltInCtrlRamRoute.SelectReferenceTemplates(matches, referenceLength,
                static match => match.Selection.Layout.Size.Length,
                static match => DeclaresReferenceEnvelope(match.Selection));
        if (candidates.Length != 1)
        {
            return new BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused(
                BuiltInCtrlRamRoute.CreateReferenceLengthRefusal(plan, referenceLength,
                    matches.Select(static match => match.Selection.Layout.Size.Length).OfType<long>(),
                    BuiltInCtrlRamRoute.AcceptsLongerReference(matches, static match => match.Selection.Layout.Size.Length,
                        static match => DeclaresReferenceEnvelope(match.Selection))));
        }
        (CapabilityRouteIdentity selectedIdentity, IcCatalogSelectionDeclaration selectedDeclaration, IcRuleSelection selectedRule) = candidates[0];
        BuiltInFirmwareSourceResult<CanonicalDynamicRoute> publication = ReadDynamicRoute(selectedIdentity);
        if (publication is BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused publicationRefused)
        {
            return new BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused(publicationRefused.Refusal);
        }
        BuiltInFirmwareSourceResult<MetadataPlanDefinition> metadata = ReadCtrlRamReportMetadata(selectedIdentity);
        return metadata is BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused metadataRefused
            ? new BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused(metadataRefused.Refusal)
            : new BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Available(new(selectedIdentity,
                referenceLength > selectedRule.Layout.Size.Length && selectedRule.Layout.SourceEnvelope is { } envelope
                    ? new V2RuntimeReferenceReplaceSourceEnvelope(selectedRule.Layout.Size.Length.Value,
                        envelope.Binding.ExpectedOuterLengths, envelope.Binding.UnexpectedLengthIssueCode) : null,
                metadata.Require(), (topology, reference, request) => IcDocument.Bind(() => Compilation.CompileRuntimeReferenceReplace(
                    selectedIdentity, selectedDeclaration, [reference], request, topology),
                    IcBuiltInFirmwareRouteCompilation.DynamicFailure<CompiledComposition>)));
    }

    internal BuiltInFirmwareSourceResult<List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>> ReadCtrlRamCandidates(
        LegacyCombinerPostbuildCommandPlan plan)
    {
        return IcDocument.Bind(() => MatchCtrlRamCandidates(plan), IcBuiltInFirmwareRouteCompilation.DynamicFailure<List<(CapabilityRouteIdentity Identity,
            IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>>);
    }

    private BuiltInFirmwareSourceResult<List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>> MatchCtrlRamCandidates(
        LegacyCombinerPostbuildCommandPlan plan)
    {
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>>.Refused(refused.Refusal);
        }
        List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)> matches = [];
        foreach (IcPublishedRoute row in _catalog.Value.Require().PublishedRoutes.Where(row =>
            row.Publication.Axes.IcId == plan.Profile.IcId && row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            row.Profiles.Length == 1))
        {
            CapabilityRouteIdentity identity = new(plan.Profile.IcId, ExperienceIds.CtrlRamReplace,
                row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
            ImmutableArray<IcCatalogSelectionDeclaration> declarations = [.. row.Publication.Selections.Where(declaration =>
                declaration.Facts.TryGetValue("ic-count", out IcFactValue? count) && IcRuleSelector.ParseInteger(count) == plan.TopologyCount)];
            bool exactCount = !declarations.IsEmpty;
            if (!exactCount)
            {
                declarations = row.Publication.Selections;
            }
            foreach (IcCatalogSelectionDeclaration declaration in declarations.Where(declaration =>
                declaration.Facts.ContainsKey("ic-count")))
            {
                ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(plan.TopologyCount));
                BuiltInFirmwareSourceResult<IcRuleSelection> selected = Compilation.SelectDynamicDeclaration(identity,
                    declaration, facts, out _);
                if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused selectionRefused)
                {
                    if (!exactCount && IsCountMismatch(selectionRefused.Refusal))
                    {
                        continue;
                    }
                    return new BuiltInFirmwareSourceResult<List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>>.Refused(selectionRefused.Refusal);
                }
                IcRuleSelection selection = selected.Require();
                BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> command = Publication.ReadDynamicPostbuild(selection, identity.IcId);
                if (command is BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Refused commandRefused)
                {
                    return new BuiltInFirmwareSourceResult<List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>>.Refused(commandRefused.Refusal);
                }
                if (command.Require().Profile.ProcessorId == plan.Profile.ProcessorId &&
                    command.Require().Selector.Token == plan.Selector.Token && command.Require().Branch == plan.Branch)
                {
                    matches.Add((identity, declaration, selection));
                }
            }
        }
        return matches.Count == 0
            ? Missing<List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>>($"Dynamic.CtrlRam.BranchProcessorAndCount[{plan.Profile.IcId}/{plan.Profile.ProcessorId}/{plan.Branch}/{plan.TopologyCount}]")
            : new BuiltInFirmwareSourceResult<List<(CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)>>.Available(matches);
    }

    // Only a declaration that does not cover this count may be passed over: outside its interval, without
    // a declared interval, or selecting another layout than the published one. Every other refusal stands.
    internal static bool IsCountMismatch(BuiltInFirmwareSourceRefusal refusal)
    {
        return refusal.IcError?.Code == IcFileErrorCode.NoVariant ||
            refusal.Fact is "Dynamic.ExactSelectedLayout" or "Dynamic.ExactPublishedSelection";
    }

    // A layout with a reference envelope also admits a reference longer than its template capacity.
    private static bool DeclaresReferenceEnvelope(IcRuleSelection selection)
    {
        return selection.Layout.SourceEnvelope is { Reference: true };
    }

    private BuiltInFirmwareSourceResult<MetadataPlanDefinition> ReadCtrlRamReportMetadata(CapabilityRouteIdentity identity)
    {
        IcPublishedRoute row = Publication.FindDynamicPublication(identity)?.Route ?? throw new InvalidOperationException("An exact route is required.");
        if (row.DynamicPublication is not { } publication)
        {
            return Missing<MetadataPlanDefinition>("Dynamic.Publication.Counterparts");
        }
        if (publication.ReportMetadataRoutes.IsEmpty)
        {
            return new BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Available(MetadataPlanDefinition.Empty);
        }
        if (publication.ReportMetadataRoutes is not [IcDynamicCounterpart counterpart])
        {
            return Missing<MetadataPlanDefinition>("Dynamic.Publication.ExactReportCounterpart");
        }
        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = ReadDynamicCounterpart(identity, counterpart);
        return result is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused refused
            ? new BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused(refused.Refusal)
            : new BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Available(
                BuiltInCtrlRamRoute.ProjectReportMetadata(result.Require().MetadataPlan, counterpart.MapId));
    }
}
