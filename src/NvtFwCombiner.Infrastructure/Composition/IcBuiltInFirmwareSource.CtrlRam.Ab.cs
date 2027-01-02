// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<CapabilityRouteIdentity> ResolveAbReferenceRoute(string icId, string number)
    {
        return IcDocument.Bind(() => MatchAbReferenceRoute(icId, number), IcBuiltInFirmwareRouteCompilation.DynamicFailure<CapabilityRouteIdentity>);
    }

    private BuiltInFirmwareSourceResult<CapabilityRouteIdentity> MatchAbReferenceRoute(string icId, string number)
    {
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Refused(refused.Refusal);
        }
        List<CapabilityRouteIdentity> matches = [];
        foreach (IcPublishedRoute row in _catalog.Value.Require().PublishedRoutes.Where(row =>
            row.Publication.Axes.IcId == icId && row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            row.Profiles.Length == 2))
        {
            CapabilityRouteIdentity identity = new(icId, ExperienceIds.CtrlRamReplace,
                row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
            BuiltInFirmwareSourceResult<CanonicalDynamicRoute> publication = ReadDynamicRoute(identity);
            if (publication is BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused publicationRefused)
            {
                return new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Refused(publicationRefused.Refusal);
            }
            IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
            BuiltInFirmwareSourceResult<IcRuleSelection> selected = Compilation.SelectDynamicDeclaration(identity, declaration, declaration.Facts, out _);
            if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused selectionRefused)
            {
                return new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Refused(selectionRefused.Refusal);
            }
            IcRuleSelection local = IcRuleCompiler.SelectBankLocal(_catalog.Value.Require(), selected.Require(), "a-bank",
                IcNumberSelectionTokens.NumberSelectorTopology(checked((int)IcRuleSelector.ParseInteger(selected.Require().Facts["ic-count"]))));
            BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> postbuild = Publication.ReadDynamicPostbuild(local, icId);
            if (postbuild is BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Refused postbuildRefused)
            {
                return new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Refused(postbuildRefused.Refusal);
            }
            if (postbuild.Require().Selector.Token == number)
            {
                matches.Add(identity);
            }
        }
        return matches is [CapabilityRouteIdentity match]
            ? new BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Available(match)
            : Missing<CapabilityRouteIdentity>("Dynamic.ReferenceBanks.ExactNumberRoute");
    }

    public BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> ReadAbCtrlRamRoute(
        CapabilityRouteIdentity identity, FirmwareArtifactPayload reference)
    {
        return ReadAbCtrlRamRoute(identity, reference, canonicalLayoutTopology: false);
    }

    internal BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> ReadAbCtrlRamRoute(
        CapabilityRouteIdentity identity, FirmwareArtifactPayload reference, bool canonicalLayoutTopology)
    {
        return IcDocument.Bind(() => InspectAbCtrlRamRoute(identity, reference, canonicalLayoutTopology),
            IcBuiltInFirmwareRouteCompilation.DynamicFailure<BuiltInAbCtrlRamRoute>);
    }

    private BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> InspectAbCtrlRamRoute(
        CapabilityRouteIdentity identity, FirmwareArtifactPayload reference, bool canonicalLayoutTopology)
    {
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused(refused.Refusal);
        }
        IcPublishedRoute? row = Publication.FindDynamicPublication(identity)?.Route;
        if (row is null || row.Profiles.Length != 2)
        {
            return Missing<BuiltInAbCtrlRamRoute>("Dynamic.ReferenceBanks.ExactRoute");
        }
        // V2 admits the requested layout before inspecting the reference's native count.
        // A missing layout association is reported only after the reference selections, whose refusal explains it.
        BuiltInFirmwareSourceResult<CanonicalCompiledRoute>? layout = null;
        if (Publication.FindDynamicBankLayouts(identity, row) is [IcPublishedRoute layoutRow])
        {
            CapabilityRouteIdentity layoutIdentity = new(identity.IcId, ExperienceIds.AbMerge,
                layoutRow.Publication.Axes.IcCountVariant, layoutRow.Publication.Axes.MapVariant);
            layout = Compilation.CompileMapBoundPublication(layoutIdentity,
                reference.LengthBytes, [new FirmwareArtifactPayload(CompositionAddressSpaceIds.DpAbInput, reference.Bytes)], [CompositionAddressSpaceIds.DpAbInput],
                identity.MapVariant, canonicalLayoutTopology || layoutRow.Publication.Axes.IcCountVariant == "selector-free" ? null :
                    IcNumberSelectionTokens.NumberSelectorTopology(checked((int)IcRuleSelector.ParseInteger(
                        row.Publication.Selections[0].Facts["ic-count"]))), declarationOnly: true);
            if (layout is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused layoutRefused)
            {
                return new BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused(layoutRefused.Refusal);
            }
        }
        // Native count is a reference fact, independent of the requested Single/Cascade route.
        // Inspect declared counts through published same-IC, same-map associations; execution still uses the requested row.
        CompositionIssue? nativeCountMismatch = null;
        IcFileError? referenceError = null;
        foreach (IcPublishedRoute referenceRow in _catalog.Value.Require().PublishedRoutes.Where(candidate =>
            candidate.Publication.Axes.IcId == identity.IcId && candidate.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            candidate.Publication.Axes.MapVariant == identity.MapVariant && candidate.Profiles.Length == 2))
        {
            CapabilityRouteIdentity referenceIdentity = new(identity.IcId, ExperienceIds.CtrlRamReplace,
                referenceRow.Publication.Axes.IcCountVariant, referenceRow.Publication.Axes.MapVariant);
            foreach (BuiltInFirmwareSourceResult<IcRuleSelection> selected in ReadAbReferenceSelections(referenceIdentity, referenceRow))
            {
                if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused selectionRefused)
                {
                    return new BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused(selectionRefused.Refusal);
                }
                IcRuleSelection selection = selected.Require();
                IcFileResult<int> inspection = IcRuleCompiler.InspectBankReplaceReference(_catalog.Value.Require(), selection, reference, out _);
                if (inspection is IcFileResult<int>.Failure { Error.Code: IcFileErrorCode.RegionOutsideLayout })
                {
                    return new BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused(new(
                        BuiltInFirmwareSourceRefusalKind.CompilationRejected, "Dynamic.ReferenceBanks.ReferenceLength")
                    {
                        CompilationIssues = [new CompositionIssue(CompositionIssueCodes.InputAddressSpaceLengthMismatch,
                            "AB Reference is shorter than its declared bank layout.", CompositionSlotIds.ReplaceBase)],
                    });
                }
                if (inspection is not IcFileResult<int>.Success native)
                {
                    (CompositionIssue? issue, bool matches) = IcRuleCompiler.InspectBankCounts(_catalog.Value.Require(), selection, reference);
                    nativeCountMismatch ??= issue;
                    if (inspection is IcFileResult<int>.Failure failure && (referenceError is null || matches))
                    {
                        referenceError = failure.Error;
                    }
                    continue;
                }
                return layout is null
                    ? Missing<BuiltInAbCtrlRamRoute>("Dynamic.ReferenceBanks.DeclaredLayoutAssociation")
                    : MaterializeAbCtrlRamRoute(identity, row, reference, layout.Require().Composition, selection, native.Value);
            }
        }
        return new BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused(new(
            BuiltInFirmwareSourceRefusalKind.CompilationRejected, "Dynamic.ReferenceBanks.NativeReference")
        {
            CompilationIssues = nativeCountMismatch is { } mismatch ? [mismatch] : BankReferenceIssues(referenceError,
                "AB Reference does not satisfy its declared bank geometry and native count."),
        });
    }

    private BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> MaterializeAbCtrlRamRoute(
        CapabilityRouteIdentity identity, IcPublishedRoute row, FirmwareArtifactPayload reference,
        CompiledComposition layout, IcRuleSelection selection, int nativeCount)
    {
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(_catalog.Value.Require(), selection, "a-bank",
            IcNumberSelectionTokens.NumberSelectorTopology(nativeCount));
        return new BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Available(new(layout,
            new ByteRange(0, local.Layout.Size.Length!.Value), nativeCount,
            requests => Compilation.CompileCtrlRamBanks(identity, row, reference, nativeCount, requests, layout)));
    }

    public AbReferenceValidation ValidateAbReference(CompiledComposition layout, ReadOnlyMemory<byte> reference)
    {
        if (layout.V2Details.Provenance.IcIdentity is not { } source ||
            source.Receipt.Tree != _capture.Value.Capture?.Identity)
        {
            return new(false, [new CompositionIssue(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode,
                "AB detection requires a bank association from the same firmware source.")]);
        }
        bool hasTrustedShape = false;
        CompositionIssue? nativeCountMismatch = null;
        IcFileError? referenceError = null;
        FirmwareArtifactPayload? payload = null;
        foreach (IcPublishedRoute row in _catalog.Value.Require().PublishedRoutes.Where(row =>
            row.Publication.Axes.IcId == source.MemberId && row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            row.Publication.Axes.MapVariant == layout.V2Details.Provenance.PhysicalContext.MapId && row.Profiles.Length == 2))
        {
            CapabilityRouteIdentity identity = new(source.MemberId, ExperienceIds.CtrlRamReplace,
                row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
            if (!Publication.FindDynamicBankLayouts(identity, row).Any(candidate =>
                candidate.Profiles[0].ProfileId == layout.V2Details.ProfileId && candidate.Profiles[0].ProfileVersion == layout.V2Details.ProfileVersion))
            {
                continue;
            }
            foreach (BuiltInFirmwareSourceResult<IcRuleSelection> selected in ReadAbReferenceSelections(identity, row))
            {
                if (selected is not BuiltInFirmwareSourceResult<IcRuleSelection>.Available available)
                {
                    continue;
                }
                payload ??= new(CompositionAddressSpaceIds.ReferenceBase, reference.Span);
                IcFileResult<int> inspected = IcRuleCompiler.InspectBankReplaceReference(_catalog.Value.Require(), available.Value,
                    payload, out bool shape);
                hasTrustedShape |= shape;
                if (inspected is IcFileResult<int>.Success)
                {
                    return new(true, []);
                }
                (CompositionIssue? issue, bool matches) = IcRuleCompiler.InspectBankCounts(_catalog.Value.Require(), available.Value, payload);
                nativeCountMismatch ??= issue;
                if (inspected is IcFileResult<int>.Failure failure && (referenceError is null || matches))
                {
                    referenceError = failure.Error;
                }
            }
        }
        return new(hasTrustedShape, nativeCountMismatch is { } mismatch ? [mismatch] : BankReferenceIssues(referenceError,
            "AB detection requires the exact declared layout and valid native bank inputs."));
    }

    private static ImmutableArray<CompositionIssue> BankReferenceIssues(IcFileError? error, string fallback)
    {
        return error is { CompilationIssues.IsEmpty: false } ? error.CompilationIssues
            : [new CompositionIssue(CompositionIssueCodes.BankReferenceInvalid, error?.Subject ?? fallback, CompositionSlotIds.ReplaceBase)];
    }
}
