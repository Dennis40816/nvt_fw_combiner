// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

// The Bootstrap factory selects this source; tests may also construct isolated captures.
internal sealed partial class IcBuiltInFirmwareSource : IBuiltInFirmwareSource
{
    internal static IcBuiltInFirmwareSource Instance { get; } = new(BuiltInIcTreeSource.Instance);

    // Lazy ExecutionAndPublication owns one immutable load or refusal per source.
    private readonly Lazy<BuiltInFirmwareSourceResult<IcRuleCatalog>> _catalog;
    private readonly Lazy<BuiltInIcTreeCaptureResult> _capture;
    private readonly Func<IcRuleCatalog, IcRuleSelection, IcRuleCompileRequest, IcFileResult<IcCompiledRulePlan>> _compileStaticPlan;

    // Publication policy is a separate immutable authority, read once for this source.
    private readonly Lazy<CanonicalCapabilityPolicySnapshot> _policy;
    private readonly Lazy<IcBuiltInFirmwarePublication> _publication;

    internal BuiltInFirmwareSourceResult<IcRuleCatalog> Catalog => _catalog.Value;
    internal BuiltInIcTreeCaptureResult Capture => _capture.Value;
    internal CanonicalCapabilityPolicySnapshot Policy => _policy.Value;
    /// <summary>Captured declaration projection shared by publication and runtime materialization.</summary>
    internal IcBuiltInFirmwarePublication Publication => _publication.Value;
    public FeatureCatalog Features => Publication.Features;
    internal IcBuiltInFirmwareRouteCompilation Compilation { get; }

    internal IcBuiltInFirmwareSource(BuiltInIcTreeSource source,
        IEnumerable<IcCatalogRoutePublication>? runtimePublications = null,
        CanonicalCapabilityPolicySnapshot? diagnosticPolicy = null,
        Func<IcRuleCatalog, IcRuleSelection, IcRuleCompileRequest, IcFileResult<IcCompiledRulePlan>>? compileStaticPlan = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        _compileStaticPlan = compileStaticPlan ?? IcRuleCompiler.Compile;
        ImmutableArray<IcCatalogRoutePublication> declarations = runtimePublications is null ? default : [.. runtimePublications];
        // Only tests supply a non-supported policy view; the default always reads the canonical owner.
        _policy = new(() => diagnosticPolicy ?? BuiltInCanonicalCapabilityPolicy.Load());
        _capture = new(source.Capture, LazyThreadSafetyMode.ExecutionAndPublication);
        // The build refuses a tree that breaks its schemas and a test repeats that check with this
        // loader, so only the embedded tree skips it at start. Every other source is validated.
        bool validate = !ReferenceEquals(source, BuiltInIcTreeSource.Instance);
        _catalog = new(() => LoadCatalog(_capture.Value, validate), LazyThreadSafetyMode.ExecutionAndPublication);
        _publication = new(() => new IcBuiltInFirmwarePublication(
            _catalog.Value.Require(), _capture.Value.Capture!, _policy, declarations), LazyThreadSafetyMode.ExecutionAndPublication);
        Compilation = new(this);
    }

    public BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> ReadGeneralMergeContracts(
        string icId, V2LogicalOutputCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused(refused.Refusal);
        }

        IcRuleCatalog catalog = _catalog.Value.Require();
        // Publication remains the existing policy owner's declared fact. In
        // particular, a logical IC layout does not create a General Merge route.
        if (!_policy.Value.Routes.Any(route =>
            route.Identity.IcId == icId && route.Identity.WorkflowId == ExperienceIds.GeneralMerge))
        {
            return Missing<BuiltInGeneralMergeContractComponents>("GeneralMerge.RoutePublication");
        }

        IcPublishedRoute[] declarations = [.. catalog.PublishedRoutes.Where(route =>
            route.Publication.Axes.IcId == icId && route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge)];
        if (declarations.Length != 1 || declarations[0].Publication.Selections.Length != 1 ||
            !declarations[0].RequestFacts.Contains("setting.requested-output-length", StringComparer.Ordinal))
        {
            return Missing<BuiltInGeneralMergeContractComponents>("GeneralMerge.DeclaredSelectionFacts");
        }
        IcCatalogSelectionDeclaration declaration = declarations[0].Publication.Selections[0];
        ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.RemoveRange(declarations[0].RequestFacts)
            .SetItem("setting.requested-fill-byte", IcFactValue.Integer(request.OutputInitializer.FillByte))
            .SetItem("setting.requested-output-length", IcFactValue.String(
                "0x" + request.OutputInitializer.Capacity.ToString("X", CultureInfo.InvariantCulture)));
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(
            catalog, icId, declaration.BindingId, facts);
        if (selected is IcFileResult<IcRuleSelection>.Failure selectionFailure)
        {
            return Reject(BuiltInFirmwareSourceRefusalKind.SelectionRejected, selectionFailure.Error);
        }

        IcRuleSelection selection = ((IcFileResult<IcRuleSelection>.Success)selected).Value;
        if (!selection.Plan.Traits.IsLogical || selection.Plan.UserMappings.Length != 1)
        {
            return Missing<BuiltInGeneralMergeContractComponents>("GeneralMerge.PlanAndSourceMapping");
        }
        if (selection.Plan.Initial.Fill != request.OutputInitializer.FillByte)
        {
            return Missing<BuiltInGeneralMergeContractComponents>("GeneralMerge.Initializer.FillByte");
        }

        string slot = selection.Plan.UserMappings[0].Input;
        IcRuleCompileRequest compileRequest = new(
            [.. request.Bindings.Select(binding => new IcResolvedInput(binding.BindingId, slot, binding.ExactLengthBytes))],
            [.. request.Mappings], []);
        IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(catalog, selection, compileRequest);
        if (result is IcFileResult<IcCompiledRulePlan>.Failure compileFailure)
        {
            return Reject(BuiltInFirmwareSourceRefusalKind.CompilationRejected, compileFailure.Error);
        }

        IcContractProjection projection = IcContractProjector.Project(
            selection, ((IcFileResult<IcCompiledRulePlan>.Success)result).Value);
        return ProjectComponents(projection);
    }

    internal static BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> ProjectComponents(
        IcContractProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        IcFileError? error = Failure(projection.InputContract) ?? Failure(projection.RegionAccessContract) ??
            Failure(projection.Context) ?? Failure(projection.MemoryGeometry);
        return error is not null
            ? Reject(BuiltInFirmwareSourceRefusalKind.ProjectionRejected, error)
            : new BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Available(new(
                ((IcFileResult<CompiledInputContract>.Success)projection.InputContract).Value,
                ((IcFileResult<CompiledRegionAccessContract>.Success)projection.RegionAccessContract).Value,
                ((IcFileResult<CompositionContextFacts>.Success)projection.Context).Value,
                ((IcFileResult<FirmwareMapGeometry?>.Success)projection.MemoryGeometry).Value));
    }

    internal BuiltInFirmwareSourceResult<T>.Refused Missing<T>(string fact)
    {
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<T>.Refused(refused.Refusal)
            : IcBuiltInFirmwarePublication.Missing<T>(fact);
    }

    private static IcFileError? Failure<T>(IcFileResult<T> result)
    {
        return (result as IcFileResult<T>.Failure)?.Error;
    }

    private static BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused Reject(
        BuiltInFirmwareSourceRefusalKind kind, IcFileError error)
    {
        return new(new(kind, error.Subject ?? "GeneralMerge.Contract", error)
        {
            CompilationIssues = error.CompilationIssues,
        });
    }

    private static BuiltInFirmwareSourceResult<IcRuleCatalog> LoadCatalog(BuiltInIcTreeCaptureResult result, bool validate)
    {
        if (result.Refusal is { } refusal)
        {
            return new BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CaptureRejected, "EmbeddedIcTree.Capture", CaptureRefusal: refusal));
        }

        BuiltInIcTreeCapture capture = result.Capture ??
            throw new InvalidOperationException("A successful IC capture must contain its immutable sources.");
        return IcFileTreeLoader.Load(capture.Sources, validate: validate) switch
        {
            IcFileResult<IcRuleCatalog>.Success success => new BuiltInFirmwareSourceResult<IcRuleCatalog>.Available(success.Value),
            IcFileResult<IcRuleCatalog>.Failure failure => new BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.SelectionRejected, "EmbeddedIcTree.Catalog", failure.Error)),
            _ => throw new InvalidOperationException("Unknown IC file result."),
        };
    }
}
