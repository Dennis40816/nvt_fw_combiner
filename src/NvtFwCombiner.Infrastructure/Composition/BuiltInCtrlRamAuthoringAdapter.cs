using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>Adapts trusted CtrlRAM profiles and maps to the Application authoring use case.</summary>
internal sealed partial class BuiltInCtrlRamAuthoringAdapter(
    IBuiltInFirmwareSource firmwareSource,
    ICanonicalCapabilityQuery catalog,
    ICompositionCapabilityExperience projection) : ICtrlRamAuthoringAdapter
{
    private readonly IBuiltInFirmwareSource _firmwareSource =
        firmwareSource ?? throw new ArgumentNullException(nameof(firmwareSource));
    private readonly ICanonicalCapabilityQuery _catalog =
        catalog ?? throw new ArgumentNullException(nameof(catalog));
    private readonly ICompositionCapabilityExperience _projection =
        projection ?? throw new ArgumentNullException(nameof(projection));

    public CtrlRamInspectionDisplay GetDiscoveryDisplay(
        string icId,
        string number)
    {
        LegacyCombinerPostbuildProfile? declaredProfile =
            BuiltInFirmwareInspection.ResolveDeclaredPostbuildProfileForDisplay(icId);
        return CreateDisplay(
            icId,
            number,
            declaredProfile,
            commonFwVersion: null,
            hasReadableBase: false);
    }

    public CtrlRamInspectionDisplay GetDiscoveryDisplayFromAcceptedBase(
        string icId,
        string number,
        ReadOnlyMemory<byte> acceptedBaseBytes)
    {
        LegacyCombinerPostbuildProfile? postbuildProfile =
            BuiltInFirmwareInspection.TryResolvePostbuildProfileFromAcceptedBaseForDisplay(
                _firmwareSource,
                _projection,
                icId,
                acceptedBaseBytes.Span,
                out LegacyCombinerPostbuildProfile? profile,
                out string? commonFwVersion)
                    ? profile
                    : null;
        return CreateDisplay(
            icId,
            number,
            postbuildProfile,
            commonFwVersion,
            hasReadableBase: true);
    }

    internal static CtrlRamInspectionDisplay CreateDisplay(
        string icId,
        string number,
        LegacyCombinerPostbuildProfile? postbuildProfile,
        string? commonFwVersion,
        bool hasReadableBase,
        BuiltInTpFlashMapCatalog.Catalog? catalog = null)
    {
        var selection = IcNumberSelection.FromToken(number);
        LegacyCombinerPostbuildCommandPlan? commandPlan = postbuildProfile?.ResolvePlan(selection);
        TpFlashMapProfile? tpFlashMap = BuiltInCommonFwSelector.FindTpFlashMap(icId, commonFwVersion, out string? issue, catalog);
        return MemoryLayoutProjector.ProjectCtrlRamDiscovery(
            number,
            commandPlan,
            BuiltInTpFlashMapCatalog.GetRegionsOf(
                tpFlashMap,
                selection,
                postbuildProfile,
                TpFlashMapRegionKind.CtrlRam),
            BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf(
                tpFlashMap,
                selection,
                postbuildProfile),
            hasReadableBase) with
        { Issue = issue };
    }

    public CtrlRamAuthoringCompilation Resolve(
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        CtrlRamAuthoringDraftState? firmwareVersionEdit,
        IReadOnlyDictionary<string, byte[]>? selectedInputBytes = null)
    {
        return ResolveCore(icId, number, slotPaths, firmwareVersionEdit, selectedInputBytes,
            CtrlRamCompilationPurpose.Execution);
    }

    public CtrlRamAuthoringCompilation ResolveForInspection(
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        CtrlRamAuthoringDraftState? firmwareVersionEdit,
        IReadOnlyDictionary<string, byte[]> selectedInputBytes)
    {
        ArgumentNullException.ThrowIfNull(selectedInputBytes);
        return ResolveCore(icId, number, slotPaths, firmwareVersionEdit, selectedInputBytes,
            slotPaths.Any(pair => !string.IsNullOrWhiteSpace(pair.Value) &&
                !selectedInputBytes.ContainsKey(pair.Key))
                ? CtrlRamCompilationPurpose.InputInspection
                : CtrlRamCompilationPurpose.Execution);
    }

    private CtrlRamAuthoringCompilation ResolveCore(
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        CtrlRamAuthoringDraftState? firmwareVersionEdit,
        IReadOnlyDictionary<string, byte[]>? selectedInputBytes,
        CtrlRamCompilationPurpose purpose)
    {
        if (firmwareVersionEdit is AbCtrlRamDraftState ab)
        {
            return ResolveAb(icId, number, slotPaths, ab, selectedInputBytes, purpose);
        }
        CtrlRamReplaceRunContext context =
            CreateCtrlRamReplaceRunContext(
                _firmwareSource,
                _projection,
                icId,
                number,
                slotPaths,
                firmwareVersionEdit as CtrlRamFirmwareVersionDraftState,
                selectedInputBytes,
                purpose);
        IReadOnlyDictionary<string, string> expectedPaths =
            CreateExpectedPaths(context, slotPaths);
        return TryResolveCtrlRamCapability(
                _catalog,
                context,
                out ResolvedCapability? capability,
                out IReadOnlyList<CompositionIssue> issues,
                purpose)
            ? new CtrlRamAuthoringCompilation(capability, expectedPaths, [])
            : new CtrlRamAuthoringCompilation(null, expectedPaths, issues);
    }

    public bool IsAcceptedCapability(
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        CtrlRamAuthoringDraftState? firmwareVersionEdit,
        IReadOnlyDictionary<string, byte[]>? selectedInputBytes,
        ResolvedCapability capability,
        out IReadOnlyDictionary<string, string> expectedPaths,
        out IReadOnlyList<CompositionIssue> issues)
    {
        if (capability.CompiledComposition.V2Details.Provenance.IcIdentity is not null)
        {
            expectedPaths = new Dictionary<string, string>(StringComparer.Ordinal);
            issues = [new CompositionIssue(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode,
                "Accepted IC CtrlRAM compilation requires an IC-owned branch association.", capability.Identity.RouteId)];
            return false;
        }
        if (firmwareVersionEdit is AbCtrlRamDraftState ab)
        {
            CtrlRamAuthoringCompilation resolved = ResolveAb(icId, number, slotPaths, ab, selectedInputBytes);
            expectedPaths = resolved.ExpectedPaths;
            issues = resolved.Issues;
            return capability.ExecutionAdmitted && resolved.Capability is { } current && Equals(current.Identity, capability.Identity) &&
                current.CompiledComposition.CompilationFingerprint == capability.CompiledComposition.CompilationFingerprint;
        }
        CtrlRamReplaceRunContext context =
            CreateCtrlRamReplaceRunContext(
                _firmwareSource,
                _projection,
                icId,
                number,
                slotPaths,
                firmwareVersionEdit as CtrlRamFirmwareVersionDraftState,
                selectedInputBytes);
        expectedPaths = CreateExpectedPaths(context, slotPaths);
        issues = context.ValidationIssues;
        return IsAcceptedCtrlRamCapability(
            context,
            capability);
    }

    internal enum CtrlRamCompilationPurpose
    {
        Execution,
        InputInspection,
    }

    private static Dictionary<string, string> CreateExpectedPaths(
        CtrlRamReplaceRunContext context,
        IReadOnlyDictionary<string, string> slotPaths)
    {
        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        if (context.BasePath is not null)
        {
            expected.Add(CompositionAddressSpaceIds.ReferenceBase, context.BasePath);
        }

        foreach (TpCtrlRamPostbuildSource source in context.SelectedSources)
        {
            string slotId = DynamicCtrlRamReplacementIds.Create(source.SourceId);
            if (slotPaths.TryGetValue(slotId, out string? path))
            {
                expected.Add(slotId, path);
            }
        }

        return expected;
    }
}
