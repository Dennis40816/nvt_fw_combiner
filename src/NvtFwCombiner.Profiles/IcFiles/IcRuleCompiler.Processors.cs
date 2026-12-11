// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private void AppendProcessor(IcStep step)
        {
            if (step.Run is null || !catalog.Invocations.TryGetValue(step.Run, out IcInvocation? invocation))
            {
                throw Error(IcFileErrorCode.UnsupportedStepKind, step.Run);
            }
            if (invocation is IcFooterInvocation footer)
            {
                int output = Initializations.FindIndex(static item => item.TargetSpaceId == CompositionAddressSpaceIds.OutputImage);
                CompositionOperation footerOperation = Value(StepLowering.LowerVendorFooter(step, footer, footerMethod, catalog, selection, request,
                    Spaces[CompositionAddressSpaceIds.OutputImage].Length, NextOperationSequence()));
                Spaces[footerOperation.TargetSpaceId] = new AddressSpace(footerOperation.TargetSpaceId, footerOperation.TargetRange.EndExclusive, AddressSpaceMutability.Mutable);
                Initializations[output] = ImageInitialization.Blank(footerOperation.TargetSpaceId, footerOperation.TargetRange.EndExclusive, Initializations[output].FillByte);
                Operations.Add(footerOperation);
                return;
            }
            if (invocation is not IcExternalInvocation declaration)
            {
                throw Error(IcFileErrorCode.UnsupportedStepKind, step.Run);
            }

            if (!request.Processors.TryGetValue(step.Run, out IcResolvedProcessor? resolution))
            {
                throw Error(IcFileErrorCode.MissingFact, step.Run);
            }

            AdmitResolvedProcessor(selection, declaration, resolution);
            Append(declaration.Pre);
            IcAddressedRange target = Range(declaration.Stage);
            IcAddressedRange[] reads = [.. declaration.MayRead.Select(Range)];
            IcAddressedRange[] writes = [.. declaration.MayWrite.Select(Range)];
            if (declaration.Placement is { } placed)
            {
                writes = [.. writes, Range(placed.Within)];
            }
            if (reads.Concat(writes).Any(range => range.Space != target.Space))
            {
                throw Error(IcFileErrorCode.InvalidStepFields, declaration.Id);
            }

            ExternalProcessorStagedArtifactBinding[] artifacts = [.. declaration.Artifacts.Select(artifact =>
            {
                IcAddressedRange source = Range(artifact.From);
                return new ExternalProcessorStagedArtifactBinding(artifact.Id, source.Space, source.Range);
            })];
            bool narrowsAuthority = selection.Plan.Kind == ExperienceIds.CtrlRamReplace && !selection.Plan.UserMappings.IsEmpty;
            ExternalProcessorInvocation processor = new(resolution.ProcessorId, resolution.ToolBindingId,
                reads.Select(static range => range.Range), writes.Select(static range => range.Range),
                // The shared narrower admits host sections against the final authority.
                // Catalog sections can include sources excluded by this IC declaration.
                allowedWriteRangeSections: narrowsAuthority ? [] : resolution.WriteSections,
                stagedArtifactBindings: artifacts, outputAssertions: resolution.Assertions, protocolPlan: resolution.Protocol);
            CompositionOperation operation = Value(StepLowering.Lower(new ResolvedStep(step.Id ?? declaration.Id,
                DeclaredProcessorSequence(step) ?? NextOperationSequence(),
                CompositionOperationKind.RunExternalProcessor, target.Space, target.Range,
                step.Overlap ?? resolution.OverlapPolicy, step.Reason ?? selection.Plan.Id, step.Mark)
            {
                Processor = processor,
            }));
            CompositionOperation[] mappings = narrowsAuthority ? AdmitRuntimePostbuildPolicy(resolution, operation) : [];
            IcLocator.Marker? marker = AdmitPlacementDeclaration(declaration, resolution);
            AdmitPlacedWrite(declaration, resolution, marker, operation);
            if (narrowsAuthority)
            {
                operation = V2CompositionPlanCompiler.NarrowRuleProcessorAuthority(
                    [.. selection.Layout.Regions.Values.Where(static region => region.Origin == "map" && region.Kind == "ctrlram" && region.Owner == "tp")
                        .Select(static region => region.Range).Distinct().OrderBy(static range => range.Start).ThenBy(static range => range.Length)],
                    mappings, FirmwareVersionEdit.PostbuildWriteRanges, resolution.Placement, resolution.WriteSections, resolution.Protocol, [operation])[0];
            }

            Operations.Add(operation);
        }
    }
}
