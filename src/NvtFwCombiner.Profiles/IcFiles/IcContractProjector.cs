// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

// Preparation only. A projected component is usable only through Success; a
// missing declaration is never an empty contract or runtime admission.
internal sealed record IcContractProjection(
    IcFileResult<CompiledInputContract> InputContract,
    IcFileResult<CompiledRegionAccessContract> RegionAccessContract,
    IcFileResult<CompiledOutputNamingRequirement> OutputNamingRequirement,
    IcFileResult<FirmwareMapGeometry?> MemoryGeometry,
    IcFileResult<CompositionContextFacts> Context,
    ImmutableArray<IcFileError> MissingFacts);

internal static partial class IcContractProjector
{
    internal static IcContractProjection Project(IcRuleSelection selection, IcCompiledRulePlan compiled)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(compiled);
        List<IcFileError> missing = [];
        IcFileResult<CompiledInputContract> inputs = Capture(selection, () => ProjectInputs(selection, compiled));
        IcFileResult<CompiledRegionAccessContract> access = Capture(selection, () => ProjectAccess(selection));
        IcFileResult<CompiledOutputNamingRequirement> naming = Capture(selection, () => ProjectNaming(selection, compiled));
        IcFileResult<FirmwareMapGeometry?> memory = Capture(selection, () => ProjectMemory(selection));
        IcFileResult<CompositionContextFacts> context = ProjectContext(selection);
        missing.Add(new IcFileError(IcFileErrorCode.MissingFact, selection.Plan.Mark,
            "Provenance.Identity", "IC declarations do not carry bundle/profile/family identity or the selected IC member"));
        AddFailure(inputs, missing);
        AddFailure(access, missing);
        AddFailure(naming, missing);
        AddFailure(memory, missing);
        AddFailure(context, missing);
        return new IcContractProjection(inputs, access, naming, memory, context, [.. missing]);
    }

    private static IcFileResult<CompositionContextFacts> ProjectContext(IcRuleSelection selection)
    {
        V2CompilationContextKind? kind = selection.Plan.Kind switch
        {
            ExperienceIds.GeneralMerge => V2CompilationContextKind.LogicalOutput,
            ExperienceIds.GeneralReplace or ExperienceIds.CtrlRamReplace => V2CompilationContextKind.RuntimeReferenceReplace,
            ExperienceIds.StandardMerge or ExperienceIds.AbMerge => V2CompilationContextKind.ResolvedMap,
            _ => null,
        };
        return kind is { } admitted
            ? new IcFileResult<CompositionContextFacts>.Success(new CompositionContextFacts(admitted, selection.Plan.Kind))
            : new IcFileResult<CompositionContextFacts>.Failure(new IcFileError(
                IcFileErrorCode.UnsupportedPlan, selection.Plan.Mark, "Context.Kind", selection.Plan.Kind));
    }

    private static IcFileResult<CompiledInputContract> ProjectInputs(IcRuleSelection selection, IcCompiledRulePlan compiled)
    {
        // General's neutral lowering owner already declares role, extension,
        // normalization and cardinality. Fixed IC inputs do not declare all of
        // those facts, so they cannot yet construct a complete Domain contract.
        if (selection.Plan.UsesInputs.IsEmpty)
        {
            return Missing<CompiledInputContract>(selection, "InputContract.Slots", "input declarations are required");
        }
        if (selection.Plan.Kind != ExperienceIds.GeneralMerge)
        {
            string slot = selection.Plan.UsesInputs.Order(StringComparer.Ordinal).First();
            return Missing<CompiledInputContract>(selection,
                $"InputContract.Slots[{slot}].AcceptedExtensions", "accepted extensions and canonical role are not declared");
        }
        if (selection.Plan.UsesInputs is not [string source] ||
            !selection.Layout.Inputs.TryGetValue(source, out IcInput? declaration) ||
            declaration.Kind != "source" || !declaration.Required || declaration.MinimumCount != 1 ||
            declaration.MaximumCount is not null || declaration.MinimumLength != 1 ||
            declaration.MaximumLength != int.MaxValue || !declaration.Sizes.IsEmpty ||
            declaration.Padding is not null || declaration.TooShort != "reject" ||
            declaration.TooLong is not ("coverage-warning" or "reject"))
        {
            return Missing<CompiledInputContract>(selection, "InputContract.Slots", "unsupported General source declaration");
        }

        CompositionInputSlotDefinition definition = GeneralRuleLowering.RuleGeneralSlot(source,
            CompiledInputArtifactClass.Auxiliary, CompiledInputSlotCardinality.OneOrMore);
        CompiledInputSlotRequirement slotRequirement = new(definition,
            (CompiledBoundedInputLengthRequirement)definition.LengthRequirement);
        CompiledInputSpaceBinding[] bindings = [.. compiled.Plan.AddressSpaces
            .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(space => new CompiledInputSpaceBinding(space.AddressSpaceId, source, CompiledInputInstancePolicy.PerBinding))];
        return new IcFileResult<CompiledInputContract>.Success(new CompiledInputContract([slotRequirement], bindings));
    }

    private static IcFileResult<CompiledRegionAccessContract> ProjectAccess(IcRuleSelection selection)
    {
        return selection.Plan.Kind == ExperienceIds.GeneralMerge
            ? new IcFileResult<CompiledRegionAccessContract>.Success(new CompiledRegionAccessContract([], []))
            : Missing<CompiledRegionAccessContract>(selection, "RegionAccessContract.Requirements",
                "IC access declarations lack profile reasons, allowed subregions and logical view identities");
    }

    private static IcFileResult<CompiledOutputNamingRequirement> ProjectNaming(IcRuleSelection selection, IcCompiledRulePlan compiled)
    {
        if (compiled.Naming != selection.Naming)
        {
            return new IcFileResult<CompiledOutputNamingRequirement>.Failure(new IcFileError(
                IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, "OutputNamingRequirement", "compiled naming differs from selection"));
        }
        // No second renderer: Domain alone selects and validates the renderer.
        // Dynamic token declarations cannot silently become legacy unspecified
        // sources, particularly run-date-local versus the product UTC date.
        return selection.Naming.Template.Contains('{') || !selection.Naming.Tokens.IsEmpty
            ? Missing<CompiledOutputNamingRequirement>(selection, "OutputNamingRequirement.TokenRequirements",
                "typed token source, metadata binding and date authority require explicit reconciliation")
            : new IcFileResult<CompiledOutputNamingRequirement>.Success(new CompiledOutputNamingRequirement(
                selection.Naming.Template, !selection.Naming.Locked, CompiledOutputInvalidCharacterPolicy.Reject, []));
    }

    private static IcFileResult<T> Capture<T>(IcRuleSelection selection, Func<IcFileResult<T>> project)
    {
        try
        {
            return project();
        }
        catch (IcBindingException error)
        {
            return new IcFileResult<T>.Failure(error.Error);
        }
        catch (ArgumentException error)
        {
            return new IcFileResult<T>.Failure(new IcFileError(IcFileErrorCode.InvalidCompilation,
                selection.Plan.Mark, typeof(T).Name, error.Message));
        }
        catch (OverflowException)
        {
            return new IcFileResult<T>.Failure(new IcFileError(IcFileErrorCode.RangeOverflow,
                selection.Plan.Mark, typeof(T).Name));
        }
    }

    private static IcFileResult<T>.Failure Missing<T>(IcRuleSelection selection, string path, string reason)
    {
        return new IcFileResult<T>.Failure(new IcFileError(IcFileErrorCode.MissingFact,
            selection.Plan.Mark, path, reason));
    }

    private static void AddFailure<T>(IcFileResult<T> result, List<IcFileError> missing)
    {
        if (result is IcFileResult<T>.Failure failure)
        {
            missing.Add(failure.Error);
        }
    }
}
