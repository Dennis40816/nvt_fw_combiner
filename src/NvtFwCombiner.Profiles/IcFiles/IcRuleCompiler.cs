// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private const string InvalidVersionEdit = "profile.v2.runtime-reference-replace.firmware-version-edit-invalid";

    internal static IcFileResult<IcCompiledRulePlan> Compile(
        IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request)
    {
        return Capture(selection, () =>
        {
            IcFooterMethod? footerMethod = StepLowering.AdmitVendorFooter(catalog, selection, request);
            if (footerMethod is not null)
            {
                selection = selection with { Facts = selection.Facts.SetItem("setting.vendor-footer", IcFactValue.Boolean(true)) };
            }
            return new Compilation(catalog, selection, request, footerMethod).Compile();
        });
    }

    private static IcFileResult<T> Capture<T>(IcRuleSelection selection, Func<T> compile)
    {
        try
        {
            return new IcFileResult<T>.Success(compile());
        }
        catch (IcBindingException error)
        {
            return new IcFileResult<T>.Failure(error.Error);
        }
        catch (ArgumentException error)
        {
            // Domain constructors own range, overlap and shape invariants.
            return new IcFileResult<T>.Failure(new(IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, error.Message));
        }
        catch (OverflowException)
        {
            return new IcFileResult<T>.Failure(new(IcFileErrorCode.RangeOverflow, selection.Plan.Mark, selection.Plan.Id));
        }
    }

    private static IcBindingException CompilationError(IcRuleSelection selection, IEnumerable<CompositionIssue> issues)
    {
        CompositionIssue[] ordered = CompositionOperationAdmission.OrderIssues(issues);
        return new IcBindingException(new IcFileError(IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, ordered[0].Code)
        {
            CompilationIssues = [.. ordered],
        });
    }

    private sealed partial class Compilation(IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request,
        IcFooterMethod? footerMethod)
    {
        // Private scratch, confined to one synchronous compile call; published
        // state is copied into Domain's immutable plan in the outer boundary.
        private Dictionary<string, AddressSpace> Spaces { get; } = new(StringComparer.Ordinal);
        private List<ImageInitialization> Initializations { get; } = [];
        private List<CompositionOperation> Operations { get; } = [];
        private List<CompiledValidationRequirement> Validations { get; } = [];
        private FirmwareVersionLowering.RuntimeFirmwareVersionEditLowering FirmwareVersionEdit { get; set; } =
            FirmwareVersionLowering.RuntimeFirmwareVersionEditLowering.Empty;

        private bool _sourceChecksLowered;
        private SourceEnvelopeExtent? Envelope { get; set; }
        private bool TruncatesSources => selection.Plan.UserMappings.Any(
            mapping => selection.Layout.Inputs[mapping.Input].TooLong == "truncate-warning");

        internal IcCompiledRulePlan Compile()
        {
            if (selection.Plan.Traits.IsLogical)
            {
                return new IcCompiledRulePlan(LowerGeneral(), selection.Naming);
            }

            AdmitBankLayout(selection);
            Initialize();
            Append(selection.Plan.Pre);
            AppendMappings();
            List<CompositionIssue> issues = [];
            FirmwareVersionEdit = LowerFirmwareVersionEdit(issues);
            Operations.AddRange(FirmwareVersionEdit.Operations);
            Validations.AddRange(FirmwareVersionLowering.CreateRuntimeFirmwareVersionValidations(request.FirmwareVersionEdit));
            int? checkedOperationCount = null;
            // Report version edit and mapping overlap issues together before the processor.
            if (selection.Plan.UsesRuntimeMappings)
            {
                CheckOverlaps(issues);
                checkedOperationCount = Operations.Count;
            }
            if (issues.Count != 0)
            {
                throw CompilationError(selection, issues);
            }
            Append(selection.Plan.Steps);
            Append(selection.Plan.Post);
            LowerSourceChecks();
            // Steps and postprocessors only append to the operation list.
            if (Operations.Count != checkedOperationCount)
            {
                CheckOverlaps(issues);
            }
            if (issues.Count != 0)
            {
                throw selection.Error(IcFileErrorCode.InvalidCompilation, issues[0].Message);
            }
            CompositionPlan plan = new(Initializations, CompositionAddressSpaceIds.OutputImage, OrderedSpaces(), Operations);
            return new IcCompiledRulePlan(plan, selection.Naming)
            {
                Validations = [.. Validations],
                SourceEnvelope = Envelope,
            };
        }

        private void Initialize()
        {
            if (selection.Plan.UsesRuntimeMappings)
            {
                if (request.PreparedReference?.Matches(selection, request) != true)
                {
                    _ = Value(IcRuntimeReferenceInputs.Admit(selection, new(
                        request.Inputs.Select(static input => input is null ? null! : new V2ExplicitMappingInputBinding(
                            input.BindingId, input.SlotId, input.Length)), request.Mappings)));
                }
            }
            else
            {
                _ = Value(IcFileIdIndex.RequireUnique(request.Inputs.Select(input => new IdDeclaration("binding", input.BindingId, selection.Plan.Mark))));
            }
            Envelope = IcSourceContracts.ResolveEnvelope(selection, request);
            foreach (IcResolvedInput input in request.Inputs)
            {
                if (!selection.Plan.UsesInputs.Contains(input.SlotId, StringComparer.Ordinal) ||
                    !selection.Layout.Inputs.TryGetValue(input.SlotId, out IcInput? declaration))
                {
                    throw selection.Error(IcFileErrorCode.DanglingReference, input.SlotId);
                }

                Spaces.Add(input.BindingId, IcRuleInputGeometry.CreateRuleInputAddressSpace(
                    declaration, input.BindingId, input.Length, selection.Plan.Mark,
                    isCloneSource: selection.Plan.Initial.Kind == IcInitialKind.Clone &&
                        StringComparer.Ordinal.Equals(selection.Plan.Initial.Input, input.SlotId),
                    envelope: Envelope is { } envelope &&
                        input.SlotId == envelope.SourceSlotId ? envelope : null,
                    isExactCapacity: selection.Layout.SourceEnvelope is { Reference: false } declaredEnvelope &&
                        input.SlotId == declaredEnvelope.Binding.SourceSlotId && input.Length == selection.Layout.Size.Length,
                    preserveWholeInput: IcRuleInputGeometry.WholeInputTemplateLength(selection, input.SlotId) is not null));
            }

            foreach (string slot in selection.Plan.UsesInputs)
            {
                IcInput declaration = selection.Layout.Inputs[slot];
                int count = request.Inputs.Count(input => input.SlotId == slot);
                if (((declaration.Required || count > 0) && count < declaration.MinimumCount) ||
                    (declaration.MaximumCount is { } maximum && count > maximum))
                {
                    throw selection.Error(IcFileErrorCode.MissingFact, slot);
                }
            }

            AddInitialization(CompositionAddressSpaceIds.OutputImage, selection.Plan.Initial);
            if (!selection.Plan.UsesRuntimeMappings)
            {
                LowerSourceChecks();
            }
        }

        private void Append(ImmutableArray<IcStep> steps)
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
                    AppendOverlay(step);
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
                        throw selection.Error(IcFileErrorCode.InvalidStepFields, step.Diagnostic);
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

        private void AddInitialization(string targetSpace, IcInitial initial)
        {
            long length = ResolveExtent(initial.Length ?? selection.Layout.Size);
            if (targetSpace == CompositionAddressSpaceIds.OutputImage && Envelope is { } envelope)
            {
                length = envelope.ActualOutputLength;
            }
            IcResolvedInput? source = initial.Input is { } slot
                ? request.Inputs.FirstOrDefault(input => input.SlotId == slot) : null;
            if (initial.Kind == IcInitialKind.Clone && source is null)
            {
                throw selection.Error(IcFileErrorCode.MissingFact, initial.Input);
            }
            if (initial.SizeWithoutSource is { } withoutSource && initial.Length is not { LongestInputLength: true })
            {
                length = source is not null ? Spaces[source.BindingId].Length : ResolveExtent(withoutSource);
            }

            Spaces.Add(targetSpace, new AddressSpace(targetSpace, length, AddressSpaceMutability.Mutable));
            Initializations.Add(initial.Kind switch
            {
                IcInitialKind.Blank => ImageInitialization.Blank(targetSpace, length, initial.Fill!.Value),
                IcInitialKind.Clone => ImageInitialization.Reference(targetSpace, source!.BindingId, length),
                _ => throw selection.Error(IcFileErrorCode.InvalidStepFields, targetSpace),
            });
        }

        private void AppendPrimitive(IcStep step)
        {
            if (CopiesSourceTail(step) && IcRuleRanges.Resolve(selection.Layout, step.From!).Range.Start ==
                Spaces[Input(step.From!.Space).BindingId].Length)
            {
                return;
            }
            IcAddressedRange target = step.To is { } to ? Range(to, step) : throw selection.Error(IcFileErrorCode.UnsupportedStepKind, step.Kind.ToString());
            IcAddressedRange? source = step.From is { } from ? Range(from, step) : null;
            if (step.Kind == IcStepKind.Copy && source is { } copied &&
                step.To is IcEndpoint.Region { Offset: 0, Length: null } root && root.RegionId == selection.Plan.Initial.Root &&
                step.From is IcEndpoint.Region { Offset: 0, Length: null } seed && seed.RegionId == root.RegionId)
            {
                target = target with { Range = new ByteRange(target.Range.Start, copied.Range.Length) };
            }
            CompositionOperationKind kind = step.Kind switch
            {
                IcStepKind.Copy => CompositionOperationKind.CopyRange,
                IcStepKind.Replace => CompositionOperationKind.ReplaceRange,
                IcStepKind.Fill => CompositionOperationKind.FillRange,
                IcStepKind.Patch => CompositionOperationKind.PatchScalar,
                IcStepKind.Transform => CompositionOperationKind.TransformScalar,
                IcStepKind.Integrity or IcStepKind.Initialize or IcStepKind.Overlay or IcStepKind.CheckNonUniform =>
                    throw selection.Error(IcFileErrorCode.UnsupportedStepKind, step.Kind.ToString()),
                _ => throw selection.Error(IcFileErrorCode.UnsupportedStepKind, step.Kind.ToString()),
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
            return Range(endpoint, null);
        }

        private IcAddressedRange Range(IcEndpoint endpoint, IcStep? writer)
        {
            IcAddressedRange addressed = IcRuleRanges.Resolve(selection.Layout, endpoint);
            string space = selection.Layout.Inputs.ContainsKey(addressed.Space)
                ? Input(addressed.Space).BindingId
                : Spaces.TryGetValue(addressed.Space, out AddressSpace? declared) && declared.Mutability == AddressSpaceMutability.Mutable
                    ? addressed.Space : throw selection.Error(IcFileErrorCode.DanglingReference, addressed.Space);
            IcAddressedRange resolved = endpoint is IcEndpoint.Region { Offset: 0, Length: null } reference &&
                (reference.RegionId == selection.Plan.Initial.Root || (writer is not null && CopiesSourceTail(writer))) &&
                (selection.Plan.Initial.SizeWithoutSource is not null || selection.Plan.Initial.Length is { LongestInputLength: true })
                ? new IcAddressedRange(space, ByteRange.FromStartEndExclusive(addressed.Range.Start, Spaces[space].Length))
                : addressed with { Space = space };
            return Envelope is not null && !Spaces[space].Contains(resolved.Range)
                ? throw OutsideSource(writer)
                : resolved;
        }

        private bool CopiesSourceTail(IcStep step)
        {
            return Envelope is not null && step.Kind == IcStepKind.Copy &&
                step.From is IcEndpoint.Region { Offset: 0, Length: null } source && source.Space == selection.Plan.Initial.Input &&
                step.To is IcEndpoint.Region { Space: CompositionAddressSpaceIds.OutputImage, Offset: 0, Length: null } target &&
                source.RegionId == target.RegionId && selection.Plan.Initial.Root is { } root &&
                selection.Layout.Regions[source.RegionId].Range.EndExclusive == selection.Layout.Regions[root].Range.EndExclusive;
        }

        // The refusal is the same; an LDC paste beyond the DP also gets a sentence that names the cause.
        private IcBindingException OutsideSource(IcStep? writer)
        {
            IcFileError error = selection.Error(IcFileErrorCode.InvalidCompilation, "profile.v2.plan.invalid-view").Error;
            if (writer?.From?.Space != "ldc-input" || Envelope!.SourceSlotId != "dp-input")
            {
                return new(error);
            }
            string ic = string.Join('/', selection.Binding.IcRefs);
            string end = FormattableString.Invariant($"0x{selection.Plan.AllSteps
                .Where(step => step.From?.Space == "ldc-input" && step.To is not null && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark))
                .Max(step => IcRuleRanges.Resolve(selection.Layout, step.To!).Range.EndExclusive):X}");
            return new(error with
            {
                CompilationIssues = [new CompositionIssue("STANDARD_LDC_DP_TOO_SHORT",
                    $"The DP file is too short to hold the LDC data for {ic}, which ends at {end}.", "dp-input", arguments: [ic, end])],
            });
        }

        private IcResolvedInput Input(string slot)
        {
            IcResolvedInput[] bindings = [.. request.Inputs.Where(input => input.SlotId == slot)];
            return bindings is [IcResolvedInput input] ? input : throw selection.Error(IcFileErrorCode.MissingFact, slot);
        }

        private long ResolveExtent(IcExtent extent)
        {
            return extent.LongestInputLength
                ? IcRuleInputGeometry.LongestCapturedInputLength(selection, request.Inputs)
                : extent.Length ?? (extent.Reference is { } reference
                ? reference == "output" ? ResolveExtent(selection.Layout.Size) : selection.Layout.Extents[reference]
                : extent.Setting is { } setting && selection.Facts.TryGetValue("setting." + setting, out IcFactValue? value)
                    ? checked((long)Value(HexRangeParser.ParseUnsigned(value.Text, selection.Plan.Mark)))
                    : throw selection.Error(IcFileErrorCode.MissingFact, extent.Reference ?? extent.Setting));
        }

        // A runtime mapping request lowers these after postbuild admission. Compile calls this again
        // after the last step, so a plan without an integrity step keeps its source checks.
        private void LowerSourceChecks()
        {
            if (_sourceChecksLowered)
            {
                return;
            }

            _sourceChecksLowered = true;
            IcSourceContracts.LowerChecks(selection, request, Validations);
        }

        private AddressSpace[] OrderedSpaces()
        {
            if (selection.Layout.MutableSpaceOrder.IsEmpty)
            {
                return [.. Spaces.Values];
            }

            HashSet<string> remaining = Spaces.Values
                .Where(static space => space.Mutability == AddressSpaceMutability.Mutable)
                .Select(static space => space.AddressSpaceId).ToHashSet(StringComparer.Ordinal);
            return !selection.Layout.MutableSpaceOrder.All(remaining.Remove) || remaining.Count != 0
                ? throw selection.Error(IcFileErrorCode.InvalidField, "mutable-space-order")
                : [.. Spaces.Values.Where(static space => space.Mutability == AddressSpaceMutability.Immutable),
                    .. selection.Layout.MutableSpaceOrder.Select(id => Spaces[id])];
        }

        private FirmwareVersionLowering.RuntimeFirmwareVersionEditLowering LowerFirmwareVersionEdit(List<CompositionIssue> issues)
        {
            if (request.FirmwareVersionEdit is null)
            {
                return FirmwareVersionLowering.RuntimeFirmwareVersionEditLowering.Empty;
            }

            string? referenceSlotId = selection.Plan.Initial.Input;
            return !selection.Plan.Traits.IsCtrlRam || !selection.Layout.Banks.IsEmpty ||
                request.FirmwareVersionMap is not { } map || referenceSlotId is null
                ? throw selection.Error(IcFileErrorCode.InvalidCompilation, InvalidVersionEdit)
                : FirmwareVersionLowering.LowerRuntimeFirmwareVersionEdit(
                    CompositionAddressSpaceIds.OutputImage, referenceSlotId, map, TruncatesSources, selection.ActiveIntegritySteps.Any(),
                    request.FirmwareVersionEdit,
                    map.ImageMap.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal), issues);
        }

        private void AppendOverlay(IcStep step)
        {
            if (!step.FromFields.IsEmpty || step.To is not { Space: CompositionAddressSpaceIds.OutputImage } target)
            {
                throw selection.Error(IcFileErrorCode.UnsupportedStepKind, step.Kind.ToString());
            }

            IcAddressedRange destination = Range(target);
            List<ExclusiveMergeSlot> slots = [];
            foreach (IcEndpoint endpoint in step.OverlaySources)
            {
                if (!selection.Layout.Inputs.TryGetValue(endpoint.Space, out IcInput? declaration) ||
                    !selection.Plan.UsesInputs.Contains(endpoint.Space, StringComparer.Ordinal))
                {
                    throw selection.Error(IcFileErrorCode.DanglingReference, endpoint.Space);
                }

                bool selected = selection.Facts.ContainsKey(endpoint.Space);
                bool captured = request.Inputs.Any(input => input.SlotId == endpoint.Space);
                if (!declaration.Required && selected && !captured)
                {
                    throw selection.Error(IcFileErrorCode.InvalidField, endpoint.Space);
                }
                if (!declaration.Required && !selected)
                {
                    continue;
                }

                IcResolvedInput input = Input(endpoint.Space);
                IcAddressedRange source = endpoint is IcEndpoint.WholeInput
                    ? new IcAddressedRange(input.BindingId, new ByteRange(0, input.Length))
                    : Range(endpoint);
                if (!Spaces[input.BindingId].Contains(source.Range) || !destination.Range.Contains(source.Range))
                {
                    throw selection.Error(IcFileErrorCode.RegionOutsideParent, endpoint.Space);
                }

                slots.Add(new ExclusiveMergeSlot(endpoint.Space, input.BindingId, source.Range, source.Range));
            }

            string id = step.Id ?? $"step-{Operations.Count.ToString(CultureInfo.InvariantCulture)}";
            Operations.Add(CompositionOperation.ExclusiveMerge(id, step.Sequence ?? NextOperationSequence(),
                destination.Space, slots, step.Overlap!.Value, step.Reason ?? selection.Plan.Id));
        }

        private CompositionOperation LowerOmittedSeedFirstWrite(IcStep step, CompositionOperation operation)
        {
            return selection.Plan.Traits.IsMapBound && selection.Plan.Initial.Kind == IcInitialKind.Blank
                ? OmittedCoveringSeed.LowerFirstWrite(operation, Operations, ResolveOmittedCoveringSeeds(step))
                : operation;
        }

        private IEnumerable<OmittedCoveringSeed> ResolveOmittedCoveringSeeds(IcStep overlay)
        {
            foreach (IcStep seed in selection.Plan.AllSteps.TakeWhile(candidate => !ReferenceEquals(candidate, overlay)))
            {
                if (seed.Kind != IcStepKind.Copy || seed.From is not IcEndpoint.Region { Offset: 0, Length: null } from ||
                    seed.To is not IcEndpoint.Region { Offset: 0, Length: null } to ||
                    !selection.Layout.Inputs.TryGetValue(from.Space, out IcInput? input) ||
                    !selection.Plan.UsesInputs.Contains(input.Id, StringComparer.Ordinal) ||
                    seed.When.Conditions is not [WhenCondition<IcFactValue>.Present present] ||
                    !StringComparer.Ordinal.Equals(present.FactId, input.Id) ||
                    request.Inputs.Any(binding => binding.SlotId == input.Id) ||
                    IcRuleSelector.Matches(seed.When, selection.Facts, seed.Mark))
                {
                    continue;
                }

                IcAddressedRange source = IcRuleRanges.Resolve(selection.Layout, from);
                IcAddressedRange target = IcRuleRanges.Resolve(selection.Layout, to);
                IcRegion? wholeRegion = ResolveWholeSeedRegion(from, to, source.Range, target.Range);
                if (wholeRegion is null || !CanReadOmittedSeed(input, source.Range, seed.Mark))
                {
                    continue;
                }

                yield return new OmittedCoveringSeed(CompositionOperationKind.CopyRange, seed.Overlap!.Value,
                    IsEarlier: true,
                    OmittableSingletonInput: !input.Required && input.MinimumCount == 0 && input.MaximumCount == 1,
                    InactiveBecauseInputAbsent: true, SameWholeRegion: true,
                    target.Space, source.Range, target.Range,
                    AuthorizedWrite: target.Space == CompositionAddressSpaceIds.OutputImage &&
                        CanWriteOmittedSeed(wholeRegion) &&
                        Spaces.TryGetValue(target.Space, out AddressSpace? space) &&
                        space.Mutability == AddressSpaceMutability.Mutable && space.Contains(target.Range));
            }
        }

        private IcRegion? ResolveWholeSeedRegion(
            IcEndpoint.Region from, IcEndpoint.Region to, ByteRange source, ByteRange target)
        {
            IcRegion sourceView = selection.Layout.Regions[from.RegionId];
            IcRegion targetView = selection.Layout.Regions[to.RegionId];
            // Admit operation aliases only in their endpoint spaces when both
            // cover exactly one whole canonical map region; aliases grant no access.
            IcRegion[] regions = [.. selection.Layout.Regions.Values.Where(region =>
                region.Origin == "map" && region.Range == source && region.Range == target &&
                (sourceView.Origin == "map" ? sourceView.Id == region.Id :
                    sourceView.Origin == "operation" && sourceView.Space == from.Space) &&
                (targetView.Origin == "map" ? targetView.Id == region.Id :
                    targetView.Origin == "operation" && targetView.Space == to.Space))];
            return regions is [IcRegion wholeRegion] ? wholeRegion : null;
        }

        private bool CanWriteOmittedSeed(IcRegion wholeRegion)
        {
            Dictionary<string, FirmwareRegion> chain = new(StringComparer.Ordinal);
            for (IcRegion current = wholeRegion; ;)
            {
                if (current.Origin != "map" || current.Space != wholeRegion.Space ||
                    !current.Range.Contains(wholeRegion.Range) || current.Access is not ("explicit" or "whole") ||
                    !chain.TryAdd(current.Id, IcContractProjector.ProjectRegion(current, selection.Plan.Mark)))
                {
                    return false;
                }
                if (current.Parent is not { } parent)
                {
                    return chain.Values.All(region =>
                        CompiledRegionAccessContract.AllowsPhysicalTarget(region, wholeRegion.Range, chain));
                }
                if (!selection.Layout.Regions.TryGetValue(parent, out IcRegion? ancestor))
                {
                    return false;
                }
                current = ancestor;
            }
        }

        private bool CanReadOmittedSeed(IcInput input, ByteRange range, SourceMark mark)
        {
            try
            {
                // An absent envelope source uses the resolved map, as in product
                // lowering; other inputs must prove coverage from their declaration.
                AddressSpace space = selection.Layout.SourceEnvelope is { Binding.AllowsAbsentSource: true } envelope &&
                    envelope.Binding.SourceSlotId == input.Id
                    ? IcRuleInputGeometry.CreateRuleInputAddressSpace(input, input.Id, ResolveExtent(selection.Layout.Size), mark)
                    : IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(input, mark);
                return space.Contains(range);
            }
            catch (IcBindingException)
            {
                // An absent input with unprovable source coverage cannot be a seed.
                return false;
            }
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

    private static ScalarTransform LowerScalarTransform(IcRuleSelection selection, IcStep step,
        ScalarTransformWidth width, ScalarTransformByteOrder order)
    {
        ScalarTransformAddendSource source = step.AddendSource ??
            (selection.Plan.RequireAddendSource
                ? throw selection.Error(IcFileErrorCode.MissingFact, "transform.addend-source")
                : ScalarTransformAddendSource.Fixed);
        long addend = step.Addend ?? throw selection.Error(IcFileErrorCode.MissingFact, "transform.addend");
        return source.Kind == ScalarTransformAddendSourceKind.RegionInstanceDelta
            ? BankDeltaTransform(selection, width, order, source, addend)
            : new ScalarTransform(width, order, new BigInteger(addend), null, ScalarTransformOverflowPolicy.Reject, source);
    }

    private static ScalarTransform BankDeltaTransform(IcRuleSelection selection, ScalarTransformWidth width,
        ScalarTransformByteOrder order, ScalarTransformAddendSource source, long declaredAddend)
    {
        IcBank from = BankInstance(selection, source.SourceRegionInstanceId);
        IcBank to = BankInstance(selection, source.TargetRegionInstanceId);
        if (selection.Layout.Regions[from.Id].Space != selection.Layout.Regions[to.Id].Space)
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "transform.addend-source.address-space");
        }

        long delta = checked(to.Start - from.Start);
        return declaredAddend == delta
            ? new ScalarTransform(width, order, new BigInteger(delta), null, ScalarTransformOverflowPolicy.Reject, source)
            : throw selection.Error(IcFileErrorCode.InvalidField, "transform.addend-source.delta");
    }

    private static IcBank BankInstance(IcRuleSelection selection, string? id)
    {
        IcBank[] banks = [.. selection.Layout.Banks.Where(bank => bank.InstanceId == id)];
        return banks is not [IcBank bank] || !selection.Layout.Regions.TryGetValue(bank.Id, out IcRegion? region)
            ? throw selection.Error(IcFileErrorCode.MissingFact, id ?? "transform.addend-source")
            : region.Origin == "map" && region.Range.Start == bank.Start
                ? bank
                : throw selection.Error(IcFileErrorCode.InvalidField, bank.Id);
    }
}
