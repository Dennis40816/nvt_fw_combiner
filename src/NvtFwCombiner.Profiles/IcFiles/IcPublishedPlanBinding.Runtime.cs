// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal enum IcRuntimePlanKind { Logical, Reference, Bank }

// Supplied only after the capability definition pin has admitted this kind and tree.
internal sealed class IcRuntimePlanAuthority(IcRuntimePlanKind kind, string sourceTreeDigest, string routeId)
{
    internal IcRuntimePlanKind Kind { get; } = kind;
    internal string SourceTreeDigest { get; } = sourceTreeDigest;
    internal string RouteId { get; } = routeId;
}

internal sealed partial class IcPublishedPlanBinding
{
    internal static IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> Admit(
        IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleCatalog catalog,
        IcTreeSourceIdentity source, IcRuntimePlanAuthority? authority, IcRuleCompileRequest request,
        ImmutableDictionary<string, IcFactValue>? requestFacts = null)
    {
        IcRuntimePlanKind requestKind = route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge
            ? IcRuntimePlanKind.Logical : IcRuntimePlanKind.Reference;
        IcFileResult<IcRuleSelection> selected = SelectRuntime(route, declaration, catalog, source, authority, requestKind,
            requestFacts, request.FirmwareVersionEdit);
        if (selected is IcFileResult<IcRuleSelection>.Failure failure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure(failure.Error);
        }
        if (requestKind == IcRuntimePlanKind.Logical && requestFacts?.ContainsKey("setting.requested-output-length") != true)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure(new IcFileError(
                IcFileErrorCode.MissingFact, new SourceMark(1, 1, declaration.SourcePath), "setting.requested-output-length"));
        }
        IcRuleSelection selection = ((IcFileResult<IcRuleSelection>.Success)selected).Value;
        return BindRuntime(route, declaration, catalog, selection, IcRuleCompiler.Compile(catalog, selection, request));
    }

    internal static IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> Admit(
        IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleCatalog catalog,
        IcTreeSourceIdentity source, IcRuntimePlanAuthority? authority, IcBankReplaceCompileRequest request,
        ImmutableDictionary<string, IcFactValue>? requestFacts = null)
    {
        IcFileResult<IcRuleSelection> selected = SelectRuntime(route, declaration, catalog, source, authority, IcRuntimePlanKind.Bank,
            requestFacts, request.BaseRequest.FirmwareVersionEdit);
        if (selected is IcFileResult<IcRuleSelection>.Failure failure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure(failure.Error);
        }
        IcRuleSelection selection = ((IcFileResult<IcRuleSelection>.Success)selected).Value;
        return BindRuntime(route, declaration, catalog, selection, IcRuleCompiler.Compile(catalog, selection, request));
    }

    private static IcFileResult<IcRuleSelection> SelectRuntime(
        IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleCatalog catalog,
        IcTreeSourceIdentity source, IcRuntimePlanAuthority? authority, IcRuntimePlanKind requestKind,
        ImmutableDictionary<string, IcFactValue>? requestFacts, V2RuntimeReferenceReplaceFirmwareVersionEdit? firmwareVersionEdit)
    {
        if (firmwareVersionEdit is not null)
        {
            return new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.UnsupportedPlan,
                new SourceMark(1, 1, declaration.SourcePath), nameof(IcRuleCompileRequest.FirmwareVersionEdit)));
        }
        if (!catalog.PublishedRoutes.Any(candidate => ReferenceEquals(candidate, route)))
        {
            return new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.DanglingReference,
                new SourceMark(1, 1), "profile.v2.selection.stale"));
        }
        if (!route.Publication.Selections.Contains(declaration))
        {
            return new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.NoVariant,
                new SourceMark(1, 1, declaration.SourcePath), nameof(IcPublishedPlanRefusalKind.SelectionNotDeclared)));
        }
        if (authority is null)
        {
            return new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.RuntimeSpecializationNotDeclared,
                new SourceMark(1, 1, declaration.SourcePath), "profile.ic.runtime-specialization.not-declared"));
        }
        IcRuntimePlanKind? declaredKind = route.Publication.Axes.WorkflowId switch
        {
            ExperienceIds.GeneralMerge => IcRuntimePlanKind.Logical,
            ExperienceIds.GeneralReplace => IcRuntimePlanKind.Reference,
            ExperienceIds.CtrlRamReplace => route.DynamicPublication?.CompositeProfileId is not null
                ? IcRuntimePlanKind.Bank : IcRuntimePlanKind.Reference,
            _ => null,
        };
        bool kindMatches = authority.Kind == declaredKind && requestKind == declaredKind;
        bool treeMatches = StringComparer.Ordinal.Equals(authority.SourceTreeDigest, source.TreeDigest) &&
            StringComparer.Ordinal.Equals(authority.RouteId, route.RouteId);
        return (kindMatches, treeMatches) switch
        {
            (false, _) => new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.UnsupportedPlan,
                new SourceMark(1, 1, declaration.SourcePath), route.Publication.Axes.WorkflowId)),
            (true, false) => new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.InvalidCompilation,
                new SourceMark(1, 1, declaration.SourcePath), "capability.compilation.source-mismatch")),
            (true, true) => IcRuleSelector.SelectPublished(catalog, route, declaration, requestFacts ?? []),
        };
    }

    private static IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> BindRuntime(
        IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleCatalog catalog,
        IcRuleSelection selection, IcFileResult<IcCompiledRulePlan> compiled)
    {
        if (compiled is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure(failure.Error);
        }
        if (IcMetadataProjector.UnknownIntegrityErrors(selection.Layout).FirstOrDefault() is { } unknown)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure(unknown);
        }
        IcCompiledRulePlan plan = ((IcFileResult<IcCompiledRulePlan>.Success)compiled).Value;
        return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success((plan,
            new IcPublishedPlanBinding(route, declaration, CompiledComposition.FingerprintRulePlan(plan.Plan), selection.Facts, catalog,
                IcPublishedPlanBindingKind.Runtime)));
    }
}
