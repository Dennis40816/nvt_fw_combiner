// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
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
    ImmutableDictionary<string, IcResolvedProcessor> Processors)
{
    internal V2RuntimeReferenceReplaceFirmwareVersionEdit? FirmwareVersionEdit { get; init; }
    internal FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? FirmwareVersionMap { get; init; }
}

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
            List<CompositionIssue> requestIssues = [];
            if (selection.Plan.Kind is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace)
            {
                // Any version edit on a General plan throws inside this call, so no issue can be left in the list.
                _ = LowerFirmwareVersionEdit(selection, request, requestIssues);
                return CompileGeneral(catalog, selection, request);
            }

            AdmitBankLayout(selection);

            Compilation state = new(catalog, selection, request);
            state.Initialize();
            state.Append(selection.Plan.Pre);
            state.AppendMappings();
            state.FirmwareVersionEdit = LowerFirmwareVersionEdit(selection, request, requestIssues);
            state.Operations.AddRange(state.FirmwareVersionEdit.Operations);
            state.Validations.AddRange(V2CompositionPlanCompiler.CreateRuntimeFirmwareVersionValidations(request.FirmwareVersionEdit));
            // V2 reports version edit and overlap issues of a runtime mapping request together, before the processor.
            if (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && !selection.Plan.UserMappings.IsEmpty)
            {
                requestIssues.AddRange(state.OperationOverlapIssues());
            }
            if (requestIssues.Count != 0)
            {
                throw state.Refusal(requestIssues);
            }
            state.Append(selection.Plan.Steps);
            state.Append(selection.Plan.Post);
            state.LowerSourceChecks();
            List<CompositionIssue> overlapIssues = state.OperationOverlapIssues();
            if (overlapIssues.Count != 0)
            {
                return Failure(selection, IcFileErrorCode.InvalidCompilation, overlapIssues[0].Message);
            }
            CompositionPlan plan = new(state.Initializations, CompositionAddressSpaceIds.OutputImage,
                state.OrderedSpaces(), state.Operations);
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
        internal V2CompositionPlanCompiler.RuntimeFirmwareVersionEditLowering FirmwareVersionEdit { get; set; } =
            V2CompositionPlanCompiler.RuntimeFirmwareVersionEditLowering.Empty;

        internal void Initialize()
        {
            if (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && !selection.Plan.UserMappings.IsEmpty)
            {
                AdmitRuntimeReferenceInputs();
            }
            else
            {
                _ = Value(IcFileIdIndex.Create(request.Inputs.Select(input => new IdDeclaration("binding", input.BindingId, selection.Plan.Mark))));
            }
            AdmitSourceContracts();
            HashSet<string> wholeInputs = [.. selection.Plan.UsesInputs.Where(source =>
                IcRuleInputGeometry.WholeInputTemplateLength(selection, source) is not null)];
            HashSet<string> activeSlots = selection.Contract is { } contract
                ? IcContractProjector.ProjectActiveInputSlotIds(selection, contract) : [];
            HashSet<string> activeWholeInputs = selection.Contract is { } selectedContract
                ? [.. selectedContract.Bindings.Where(binding => wholeInputs.Contains(binding.SourceInput) &&
                    activeSlots.Contains(binding.Definition.SlotId)).Select(static binding => binding.SourceInput)] : [];
            foreach (IcResolvedInput input in request.Inputs)
            {
                if (!selection.Plan.UsesInputs.Contains(input.SlotId, StringComparer.Ordinal) ||
                    !selection.Layout.Inputs.TryGetValue(input.SlotId, out IcInput? declaration) ||
                    (selection.Contract is not null && wholeInputs.Contains(input.SlotId) && !activeWholeInputs.Contains(input.SlotId)))
                {
                    throw Error(IcFileErrorCode.DanglingReference, input.SlotId);
                }

                Spaces.Add(input.BindingId, IcRuleInputGeometry.CreateRuleInputAddressSpace(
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
                long minimum = activeWholeInputs.Contains(slot) ? Math.Max(1, declaration.MinimumCount) : declaration.MinimumCount;
                if (((declaration.Required || count > 0 || activeWholeInputs.Contains(slot)) && count < minimum) ||
                    (declaration.MaximumCount is { } maximum && count > maximum))
                {
                    throw Error(IcFileErrorCode.MissingFact, slot);
                }
            }

            AddInitialization(CompositionAddressSpaceIds.OutputImage, selection.Plan.Initial);
            if (selection.Plan.Kind != ExperienceIds.CtrlRamReplace || selection.Plan.UserMappings.IsEmpty)
            {
                LowerSourceChecks();
            }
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
                else if (step.Kind == IcStepKind.Overlay)
                {
                    AppendWholeInputOverlay(step);
                }
                else if (step.Kind == IcStepKind.CheckNonUniform)
                {
                    IcEndpoint endpoint = step.From!;
                    // An omitted optional input has no source view to inspect.
                    if (selection.Layout.Inputs.ContainsKey(endpoint.Space) &&
                        !request.Inputs.Any(binding => binding.SlotId == endpoint.Space))
                    {
                        continue;
                    }
                    IcAddressedRange source = Range(endpoint);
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
                length = source is not null ? Spaces[source.BindingId].Length : ResolveExtent(withoutSource);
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
            ResolvedStep resolved = new(step.Id ?? $"step-{Operations.Count.ToString(CultureInfo.InvariantCulture)}", step.Sequence ?? NextOperationSequence(),
                kind, target.Space, target.Range, step.Overlap!.Value, step.Reason ?? selection.Plan.Id, step.Mark)
            {
                SourceSpaceId = source?.Space,
                SourceRange = source?.Range,
                FillByte = step.Fill,
                PatchBytes = step.Kind == IcStepKind.Patch ? Patch(step.Scalar!, width, order) : [],
                Transform = step.Kind == IcStepKind.Transform ? LowerScalarTransform(selection, step, width, order) : null,
            };
            Operations.Add(LowerOmittedSeedFirstWrite(step, Value(StepLowering.Lower(resolved))));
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
