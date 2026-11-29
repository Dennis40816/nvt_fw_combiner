// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed record IcResolvedInput(string BindingId, string SlotId, long Length);

// Application retains protocol selection, command-line lowering and dynamic
// marker resolution. These are typed results of that existing owner, never an
// executable path or an arbitrary script supplied by a rule.
internal sealed record IcResolvedProcessor(
    string ProcessorId, string ToolBindingId, ExternalProcessorProtocolPlan? Protocol,
    OverlapPolicy OverlapPolicy,
    V2RuntimeReferenceReplacePostbuildPolicy? Placement = null)
{
    internal IcResolvedManifestInvocation? ManifestInvocation { get; init; }
    internal ImmutableArray<ExternalProcessorWriteRangeSection> WriteSections { get; init; } = [];
    internal ImmutableArray<ExternalProcessorOutputAssertion> Assertions { get; init; } = [];
}

internal sealed record IcRuleCompileRequest(
    ImmutableArray<IcResolvedInput> Inputs,
    ImmutableArray<ExplicitMapping> Mappings,
    ImmutableDictionary<string, IcResolvedProcessor> Processors);

// A pre-integration artifact. It deliberately has no supported/runtime-eligible
// status and no fabricated V2 bundle provenance or source identity/hash.
internal sealed record IcCompiledRulePlan(CompositionPlan Plan, IcNaming Naming)
{
    internal SourceEnvelopeExtent? SourceEnvelope { get; init; }
    internal ImmutableArray<CompiledValidationRequirement> Validations { get; init; } = [];
    internal ImmutableArray<FirmwareArtifactPayload> CapturedReferences { get; init; } = [];
    internal ImmutableDictionary<string, ImmutableArray<CompiledValidationRequirement>> BankValidations { get; init; } = [];
}

internal static partial class IcRuleCompiler
{
    internal static IcFileResult<IcCompiledRulePlan> Compile(
        IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request)
    {
        try
        {
            if (selection.Plan.Kind is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace)
            {
                return CompileGeneral(catalog, selection, request);
            }

            AdmitBankLayout(selection);

            Compilation state = new(catalog, selection, request);
            state.Initialize();
            state.Append(selection.Plan.Pre);
            state.AppendMappings();
            state.Append(selection.Plan.Steps);
            state.Append(selection.Plan.Post);
            CompositionPlan plan = new(state.Initializations, CompositionAddressSpaceIds.OutputImage,
                state.Spaces.Values, state.Operations);
            return new IcFileResult<IcCompiledRulePlan>.Success(new IcCompiledRulePlan(plan, selection.Naming)
            {
                Validations = [.. state.Validations],
                SourceEnvelope = state.Envelope,
            });
        }
        catch (IcBindingException error)
        {
            return new IcFileResult<IcCompiledRulePlan>.Failure(error.Error);
        }
        catch (ArgumentException error)
        {
            // Domain constructors are the canonical range/overlap/shape checker.
            return Failure(selection, IcFileErrorCode.InvalidCompilation, error.Message);
        }
        catch (OverflowException)
        {
            return Failure(selection, IcFileErrorCode.RangeOverflow, selection.Plan.Id);
        }
    }

    private static IcFileResult<IcCompiledRulePlan>.Failure Failure(IcRuleSelection selection, IcFileErrorCode code, string subject)
    {
        return new(new IcFileError(code, selection.Plan.Mark, subject));
    }

    private sealed partial class Compilation(IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request)
    {
        // Private scratch, confined to one synchronous compile call; published
        // state is copied into Domain's immutable plan in the outer boundary.
        internal Dictionary<string, AddressSpace> Spaces { get; } = new(StringComparer.Ordinal);
        internal List<ImageInitialization> Initializations { get; } = [];
        internal List<CompositionOperation> Operations { get; } = [];
        internal List<CompiledValidationRequirement> Validations { get; } = [];

        internal void Initialize()
        {
            AdmitSourceContracts();
            _ = Value(IcFileIdIndex.Create(request.Inputs.Select(input => new IdDeclaration("binding", input.BindingId, selection.Plan.Mark))));
            foreach (IcResolvedInput input in request.Inputs)
            {
                if (!selection.Plan.UsesInputs.Contains(input.SlotId, StringComparer.Ordinal) ||
                    !selection.Layout.Inputs.TryGetValue(input.SlotId, out IcInput? declaration))
                {
                    throw Error(IcFileErrorCode.DanglingReference, input.SlotId);
                }

                Spaces.Add(input.BindingId, RuleInputGeometry.CreateRuleInputAddressSpace(
                    declaration, input.BindingId, input.Length, selection.Plan.Mark,
                    isCloneSource: selection.Plan.Initial.Kind == IcInitialKind.Clone &&
                        StringComparer.Ordinal.Equals(selection.Plan.Initial.Input, input.SlotId),
                    envelope: Envelope is { } envelope &&
                        input.SlotId == envelope.SourceSlotId ? envelope : null,
                    isExactCapacity: selection.Layout.SourceEnvelope is { Reference: false } declaredEnvelope &&
                        input.SlotId == declaredEnvelope.Binding.SourceSlotId && input.Length == selection.Layout.Size.Length));
            }

            foreach (string slot in selection.Plan.UsesInputs)
            {
                IcInput declaration = selection.Layout.Inputs[slot];
                int count = request.Inputs.Count(input => input.SlotId == slot);
                if (((declaration.Required || count > 0) && count < declaration.MinimumCount) ||
                    (declaration.MaximumCount is { } maximum && count > maximum))
                {
                    throw Error(IcFileErrorCode.MissingFact, slot);
                }
            }

            AddInitialization(CompositionAddressSpaceIds.OutputImage, selection.Plan.Initial);
            LowerSourceChecks();
        }

        internal void Append(ImmutableArray<IcStep> steps)
        {
            foreach (IcStep step in steps)
            {
                if (!IcRuleSelector.Matches(step.When, selection.Facts, step.Mark))
                {
                    continue;
                }

                if (step.Kind == IcStepKind.Initialize)
                {
                    AddInitialization(step.InitializeTargetSpace!, step.Initial!);
                }
                else if (step.Kind == IcStepKind.Integrity)
                {
                    AppendProcessor(step);
                }
                else if (step.Kind == IcStepKind.CheckNonUniform)
                {
                    IcAddressedRange source = Range(step.From!);
                    if (Spaces[source.Space].Mutability != AddressSpaceMutability.Immutable ||
                        !Spaces[source.Space].Contains(source.Range))
                    {
                        throw Error(IcFileErrorCode.InvalidStepFields, step.Diagnostic);
                    }

                    // The existing source-view-nonuniform contract is a warning
                    // at input load, not a seventh byte-operation primitive.
                    Validations.Add(CompiledValidationRequirements.RejectUniformInputRanges(
                        step.Id ?? $"nonuniform-{Validations.Count.ToString(CultureInfo.InvariantCulture)}",
                        CompiledValidationSeverity.Warning, step.Diagnostic!, source.Space, [source.Range]));
                }
                else
                {
                    AppendPrimitive(step);
                }
            }
        }

        internal void AppendMappings()
        {
            foreach (ExplicitMapping mapping in request.Mappings.OrderBy(static mapping => mapping.Sequence).ThenBy(static mapping => mapping.MappingId, StringComparer.Ordinal))
            {
                IcResolvedInput input = request.Inputs.FirstOrDefault(input => input.BindingId == mapping.SourceBindingId)
                    ?? throw Error(IcFileErrorCode.DanglingReference, mapping.SourceBindingId);
                IcMappingPolicy policy = selection.Plan.UserMappings.FirstOrDefault(policy => policy.Input == input.SlotId)
                    ?? throw Error(IcFileErrorCode.InvalidField, input.SlotId);
                if (mapping.TargetSpaceId != CompositionAddressSpaceIds.OutputImage || mapping.TargetRegionId is not null ||
                    mapping.OverlapPolicy != policy.Overlap || policy.LengthPolicy != "exact" || policy.OnProtected != "enforce" ||
                    (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && mapping.OperationKind != ExplicitMappingOperationKind.ReplaceRange))
                {
                    throw Error(IcFileErrorCode.InvalidField, mapping.MappingId);
                }

                IcRegion[] targets = [.. policy.AllowedRegions.Select(id => selection.Layout.Regions[id])
                    .Where(region => region.Range.Contains(mapping.TargetRange))];
                IcRegion? target = targets.OrderBy(static region => region.Range.Length).FirstOrDefault();
                if (target is null || target.Access is not ("explicit" or "whole") ||
                    mapping.Alignment != (target.Alignment ?? 1) ||
                    (target.Access == "whole" && target.Range != mapping.TargetRange) ||
                    (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && (target.Kind != "ctrlram" || target.Owner != "tp")))
                {
                    throw Error(IcFileErrorCode.InvalidField, mapping.MappingId);
                }

                CompositionOperationKind kind = mapping.OperationKind switch
                {
                    ExplicitMappingOperationKind.CopyRange => CompositionOperationKind.CopyRange,
                    ExplicitMappingOperationKind.ReplaceRange => CompositionOperationKind.ReplaceRange,
                    _ => throw Error(IcFileErrorCode.UnsupportedStepKind, mapping.MappingId),
                };
                Operations.Add(Value(StepLowering.Lower(new ResolvedStep(mapping.MappingId, Operations.Count, kind,
                    mapping.TargetSpaceId, mapping.TargetRange, mapping.OverlapPolicy, mapping.Reason, selection.Plan.Mark)
                {
                    SourceSpaceId = input.BindingId,
                    SourceRange = mapping.SourceRange,
                })));
            }
        }

        private void AddInitialization(string targetSpace, IcInitial initial, long? capacity = null)
        {
            long length = capacity ?? ResolveExtent(initial.Length ?? selection.Layout.Size);
            if (targetSpace == CompositionAddressSpaceIds.OutputImage && Envelope is { } envelope)
            {
                length = envelope.ActualOutputLength;
            }
            IcResolvedInput? source = initial.Input is { } slot
                ? request.Inputs.FirstOrDefault(input => input.SlotId == slot) : null;
            if (initial.Kind == IcInitialKind.Clone && source is null)
            {
                throw Error(IcFileErrorCode.MissingFact, initial.Input);
            }
            if (initial.SizeWithoutSource is { } withoutSource)
            {
                length = source?.Length ?? ResolveExtent(withoutSource);
            }

            Spaces.Add(targetSpace, new AddressSpace(targetSpace, length, AddressSpaceMutability.Mutable));
            Initializations.Add(initial.Kind switch
            {
                IcInitialKind.Blank => ImageInitialization.Blank(targetSpace, length, initial.Fill!.Value),
                IcInitialKind.Clone => ImageInitialization.Reference(targetSpace, source!.BindingId, length),
                _ => throw Error(IcFileErrorCode.InvalidStepFields, targetSpace),
            });
        }

        private void AppendPrimitive(IcStep step)
        {
            IcAddressedRange target = step.To is { } to ? Range(to) : throw Error(IcFileErrorCode.UnsupportedStepKind, step.Kind.ToString());
            IcAddressedRange? source = step.From is { } from ? Range(from) : null;
            CompositionOperationKind kind = step.Kind switch
            {
                IcStepKind.Copy => CompositionOperationKind.CopyRange,
                IcStepKind.Replace => CompositionOperationKind.ReplaceRange,
                IcStepKind.Fill => CompositionOperationKind.FillRange,
                IcStepKind.Patch => CompositionOperationKind.PatchScalar,
                IcStepKind.Transform => CompositionOperationKind.TransformScalar,
                IcStepKind.Integrity or IcStepKind.Initialize or IcStepKind.Overlay or IcStepKind.CheckNonUniform =>
                    throw Error(IcFileErrorCode.UnsupportedStepKind, step.Kind.ToString()),
                _ => throw Error(IcFileErrorCode.UnsupportedStepKind, step.Kind.ToString()),
            };
            (ScalarTransformWidth width, ScalarTransformByteOrder order) = step.Kind is IcStepKind.Patch or IcStepKind.Transform
                ? Encoding(step.Encoding!) : (ScalarTransformWidth.OneByte, ScalarTransformByteOrder.LittleEndian);
            ResolvedStep resolved = new(step.Id ?? $"step-{Operations.Count.ToString(CultureInfo.InvariantCulture)}", Operations.Count,
                kind, target.Space, target.Range, step.Overlap!.Value, selection.Plan.Id, step.Mark)
            {
                SourceSpaceId = source?.Space,
                SourceRange = source?.Range,
                FillByte = step.Fill,
                PatchBytes = step.Kind == IcStepKind.Patch ? Patch(step.Scalar!, width, order) : [],
                Transform = step.Kind == IcStepKind.Transform ? LowerScalarTransform(selection, step, width, order) : null,
            };
            Operations.Add(Value(StepLowering.Lower(resolved)));
        }

        private IcAddressedRange Range(IcEndpoint endpoint)
        {
            IcAddressedRange addressed = IcRuleRanges.Resolve(selection.Layout, endpoint);
            string space = selection.Layout.Inputs.ContainsKey(addressed.Space)
                ? Input(addressed.Space).BindingId
                : Spaces.TryGetValue(addressed.Space, out AddressSpace? declared) && declared.Mutability == AddressSpaceMutability.Mutable
                    ? addressed.Space : throw Error(IcFileErrorCode.DanglingReference, addressed.Space);
            IcAddressedRange resolved = endpoint is IcEndpoint.Region { Offset: 0, Length: null } reference && reference.RegionId == selection.Plan.Initial.Root &&
                selection.Plan.Initial.SizeWithoutSource is not null
                ? new IcAddressedRange(space, new ByteRange(addressed.Range.Start, Spaces[CompositionAddressSpaceIds.OutputImage].Length))
                : addressed with { Space = space };
            return Envelope is not null && !Spaces[space].Contains(resolved.Range)
                ? throw Error(IcFileErrorCode.InvalidCompilation, "profile.v2.plan.invalid-view")
                : resolved;
        }

        private IcResolvedInput Input(string slot)
        {
            IcResolvedInput[] bindings = [.. request.Inputs.Where(input => input.SlotId == slot)];
            return bindings is [IcResolvedInput input] ? input : throw Error(IcFileErrorCode.MissingFact, slot);
        }

        private long ResolveExtent(IcExtent extent)
        {
            return extent.Length ?? (extent.Reference is { } reference
                ? reference == "output" ? ResolveExtent(selection.Layout.Size) : selection.Layout.Extents[reference]
                : extent.Setting is { } setting && selection.Facts.TryGetValue("setting." + setting, out IcFactValue? value)
                    ? checked((long)Value(HexRangeParser.ParseUnsigned(value.Text, selection.Plan.Mark)))
                    : throw Error(IcFileErrorCode.MissingFact, extent.Reference ?? extent.Setting));
        }

        private IcBindingException Error(IcFileErrorCode code, string? subject)
        {
            return new IcBindingException(new IcFileError(code, selection.Plan.Mark, subject));
        }
    }

    private static (ScalarTransformWidth Width, ScalarTransformByteOrder Order) Encoding(string encoding)
    {
        return encoding switch
        {
            "u8" => (ScalarTransformWidth.OneByte, ScalarTransformByteOrder.LittleEndian),
            "u16le" => (ScalarTransformWidth.TwoBytes, ScalarTransformByteOrder.LittleEndian),
            "u16be" => (ScalarTransformWidth.TwoBytes, ScalarTransformByteOrder.BigEndian),
            "u32le" => (ScalarTransformWidth.FourBytes, ScalarTransformByteOrder.LittleEndian),
            "u32be" => (ScalarTransformWidth.FourBytes, ScalarTransformByteOrder.BigEndian),
            "u64le" => (ScalarTransformWidth.EightBytes, ScalarTransformByteOrder.LittleEndian),
            "u64be" => (ScalarTransformWidth.EightBytes, ScalarTransformByteOrder.BigEndian),
            _ => throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, new SourceMark(1, 1), encoding)),
        };
    }

    private static ImmutableArray<byte> Patch(string text, ScalarTransformWidth width, ScalarTransformByteOrder order)
    {
        ulong value = text.StartsWith("0x", StringComparison.Ordinal)
            ? Value(HexRangeParser.ParseUnsigned(text, new SourceMark(1, 1)))
            : ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong number)
                ? number : throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, new SourceMark(1, 1), text));
        byte[] bytes = new byte[(int)width];
        for (int index = 0; index < bytes.Length; index++)
        {
            bytes[order == ScalarTransformByteOrder.LittleEndian ? index : bytes.Length - 1 - index] = (byte)(value & 0xFF);
            value >>= 8;
        }

        return value == 0 ? [.. bytes] : throw new IcBindingException(new IcFileError(IcFileErrorCode.UnsignedOverflow, new SourceMark(1, 1), text));
    }
}
