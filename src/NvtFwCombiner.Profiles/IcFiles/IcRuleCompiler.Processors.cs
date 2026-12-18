// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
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
                throw selection.Error(IcFileErrorCode.UnsupportedStepKind, step.Run);
            }
            if (invocation is not IcExternalInvocation declaration)
            {
                throw selection.Error(IcFileErrorCode.UnsupportedStepKind, step.Run);
            }

            if (!request.Processors.TryGetValue(step.Run, out IcResolvedProcessor? resolution))
            {
                throw selection.Error(IcFileErrorCode.MissingFact, step.Run);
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
                throw selection.Error(IcFileErrorCode.InvalidStepFields, declaration.Id);
            }

            ExternalProcessorStagedArtifactBinding[] artifacts = [.. declaration.Artifacts.Select(artifact =>
            {
                IcAddressedRange source = Range(artifact.From);
                return new ExternalProcessorStagedArtifactBinding(artifact.Id, source.Space, source.Range);
            })];
            bool narrowsAuthority = selection.Plan.UsesRuntimeMappings;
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
                operation = PostbuildPlacementRules.NarrowRuleProcessorAuthority(
                    [.. selection.Layout.Regions.Values.Where(static region => region.Origin == "map" && region.Kind == "ctrlram" && region.Owner == "tp")
                        .Select(static region => region.Range).Distinct().OrderBy(static range => range.Start).ThenBy(static range => range.Length)],
                    mappings, FirmwareVersionEdit.PostbuildWriteRanges, resolution.Placement, resolution.WriteSections, resolution.Protocol, [operation])[0];
            }

            Operations.Add(operation);
        }

        private CompositionOperation[] AdmitRuntimePostbuildPolicy(IcResolvedProcessor resolution, CompositionOperation processor)
        {
            HashSet<string> mappingIds = request.Mappings.Select(static mapping => mapping.MappingId).ToHashSet(StringComparer.Ordinal);
            CompositionOperation[] mappings = [.. Operations.Where(operation => mappingIds.Contains(operation.OperationId))];
            int? chipCount = selection.Facts.TryGetValue("ic-count", out IcFactValue? count)
                ? checked((int)IcRuleSelector.ParseInteger(count)) : null;
            CompositionOperation admissionProcessor = resolution.Placement is null ? processor
                : IcContractProjector.ProjectPostbuildAdmissionProcessor(catalog, selection, processor);
            List<CompositionIssue> issues = [];
            PostbuildPlacementRules.ValidateRulePostbuildPolicy(selection.Layout.Size.Length!.Value, chipCount,
                TruncatesSources, resolution.Placement,
                request.Inputs.ToDictionary(static input => input.BindingId, static input => input.Length, StringComparer.Ordinal),
                mappings, [admissionProcessor], issues);
            if (issues.Count != 0)
            {
                throw CompilationError(selection, issues);
            }

            // Runtime mapping/version/processor/postbuild admission must precede IC source checks, as in V2.
            LowerSourceChecks();
            return mappings;
        }

        // Refuses an unsupported placement before any write range is resolved.
        private IcLocator.Marker? AdmitPlacementDeclaration(IcExternalInvocation declaration, IcResolvedProcessor resolution)
        {
            if (declaration.Placement is not { } placed)
            {
                return resolution.Placement is null ? null : throw selection.Error(IcFileErrorCode.UnsupportedPlan, "placed-write");
            }

            IcLocatedField? field = selection.Layout.Fields.FirstOrDefault(field => field.Id == placed.Marker);
            return selection.Plan.UsesRuntimeMappings &&
                field?.Resolved is { Kind: "structure", At: IcLocator.Marker marker }
                ? marker
                : throw selection.Error(IcFileErrorCode.UnsupportedPlan, "placed-write");
        }

        private void AdmitPlacedWrite(IcExternalInvocation declaration, IcResolvedProcessor resolution,
            IcLocator.Marker? marker, CompositionOperation operation)
        {
            if (declaration.Placement is not { } placed || marker is null)
            {
                return;
            }

            if (resolution.Placement is not { } policy)
            {
                // V2 map preparation requires the declared marker artifact identity.
                // A host-resolved policy may bind an alias; a null policy cannot resolve it.
                if (Input(marker.Space).BindingId != marker.Space)
                {
                    throw selection.Error(IcFileErrorCode.MissingFact, "placed-write");
                }

                // V2 omits placement obligations; shared authority narrowing still runs.
                return;
            }

            // This is admission of the canonical Backup contract, not another
            // marker resolver. The shared final-output validations locate and
            // audit the actual output, including ambiguity and inactive bytes.
            IcAddressedRange within = Range(placed.Within);
            IcAddressedRange search = Range(marker.Search);
            IcResolvedInput reference = Input(selection.Plan.Initial.Input
                ?? throw selection.Error(IcFileErrorCode.MissingFact, CompositionAddressSpaceIds.ReferenceBase));
            if (!selection.Facts.TryGetValue("ic-count", out IcFactValue? countFact))
            {
                throw selection.Error(IcFileErrorCode.MissingFact, "ic-count");
            }

            long count = IcRuleSelector.ParseInteger(countFact);
            IcExpectedPlacement[] matches = [.. placed.ExpectedStart.Where(expected => expected.IcCount == count)];
            if (matches is not [IcExpectedPlacement expected])
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "placed-write.expected-start");
            }

            IcAddressedRange at = Range(expected.At);
            if (selection.Plan.Initial.Kind != IcInitialKind.Clone || placed.OnMismatch != "warn" ||
                marker.Space != selection.Plan.Initial.Input || search.Space != reference.BindingId ||
                marker.Match != "unique" || marker.MatchCount is not null ||
                !marker.Bytes.AsSpan().SequenceEqual(FirmwareNvtEndFlag.MarkerBytes) ||
                marker.Offset != FirmwareNvtEndFlag.BackupStartOffsetFromMarker ||
                marker.Length < placed.Length || placed.Length != policy.FirmwareConfigBackupLength ||
                within.Space != operation.TargetSpaceId || at.Space != within.Space ||
                within.Range != policy.ResolvedProcessorAuthority ||
                at.Range != new ByteRange(policy.ExpectedFirmwareConfigBackupStart, policy.FirmwareConfigBackupLength) ||
                !within.Range.Contains(at.Range) || !operation.TargetRange.Contains(within.Range) ||
                !Spaces[reference.BindingId].Contains(search.Range) ||
                !search.Range.Contains(new ByteRange(checked(at.Range.Start - marker.Offset), marker.Bytes.Length)) ||
                !selection.Layout.Regions.TryGetValue(marker.Within, out IcRegion? allowed) ||
                !allowed.Range.Contains(within.Range) || !allowed.Range.Contains(new ByteRange(at.Range.Start, marker.Length)))
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "placed-write");
            }

            Validations.AddRange(PostbuildPlacementRules.CreateRulePlacementValidations(policy, reference.BindingId));
            IcSourceContracts.AdmitHostPolicy(selection, request, policy, Validations);
        }
    }

    private static void AdmitResolvedProcessor(
        IcRuleSelection selection, IcExternalInvocation declaration, IcResolvedProcessor processor)
    {
        bool manifest = declaration.Commands.Any(static command => command.Parameters.Family == "input-output-file");
        if (processor.ManifestInvocation is not { } resolution)
        {
            if (processor.Protocol is null)
            {
                throw selection.Error(IcFileErrorCode.MissingFact,
                    manifest ? "resolved manifest invocation" : "resolved postbuild protocol");
            }

            if (manifest)
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "manifest.protocol");
            }

            return;
        }

        RequireManifest(selection, manifest && declaration.Commands is [IcToolCommand], "manifest.command-family");
        RequireManifest(selection, processor.Protocol is null, "manifest.protocol");
        RequireManifest(selection, declaration.Kind == "legacy-combiner-v1" && declaration.Pre.IsEmpty &&
            declaration.Placement is null && processor.Placement is null &&
            processor.WriteSections.IsEmpty && processor.Assertions.IsEmpty, "manifest.shape");
        RequireManifest(selection, declaration.InvocationId == resolution.ProcessorId &&
            processor.ProcessorId == resolution.ProcessorId, "manifest.processor");
        RequireManifest(selection, declaration.ToolId == resolution.ToolId && declaration.Tool == resolution.Tool &&
            !string.IsNullOrWhiteSpace(resolution.Tool.Version) &&
            processor.ToolBindingId == resolution.ToolBindingId &&
            resolution.ToolBindingId == resolution.ToolId + "-" + resolution.Tool.Version, "manifest.tool-binding");
        IcToolCommand command = declaration.Commands[0];
        RequireManifest(selection, command.Blocks.IsEmpty, "manifest.firmware-blocks");
        IcToolParameters parameters = command.Parameters;
        RequireManifest(selection, parameters.Family == resolution.InputMode && resolution.Arguments.Length == 6,
            "manifest.command-family");
        RequireManifest(selection, parameters.Mode == resolution.Arguments[0], "manifest.command.mode");
        RequireManifest(selection, parameters.Crc == resolution.Arguments[1], "manifest.command.crc");
        RequireManifest(selection, parameters.ArtifactOrder.SequenceEqual(["a-bank", "b-bank"]) &&
            resolution.Arguments[2] == "{staging.artifact.a-bank}" &&
            resolution.Arguments[3] == "{staging.artifact.b-bank}" &&
            resolution.Arguments[4] == "{staging.outputBin}", "manifest.command.artifact-order");
        RequireManifest(selection, parameters.BOffset is > 0 && resolution.Arguments[5] ==
            "0x" + parameters.BOffset.Value.ToString("X", CultureInfo.InvariantCulture), "manifest.command.b-offset");
        AdmitManifestGeometry(selection, declaration, parameters.BOffset.GetValueOrDefault());
    }

    private static void AdmitManifestGeometry(IcRuleSelection selection, IcExternalInvocation declaration, long delta)
    {
        // The AB build tool reads each TP header at BankReferenceAdmission.PartialTpStart of its artifact. A layout whose TP
        // code starts `strip` bytes later stages every bank without its first `strip` bytes, so the header lands there again.
        long strip = StagedBankStrip(selection);
        IcAddressedRange stage = IcRuleRanges.Resolve(selection.Layout, declaration.Stage);
        RequireManifest(selection, stage.Space == "ab-combiner-work" &&
            stage.Range == new ByteRange(0, checked((2 * delta) - strip)), "manifest.stage");
        RequireManifest(selection, selection.Layout.Banks.Length == 2 && selection.Layout.Banks.Any(static bank => bank.Id == "a-bank" && bank.Start == 0) &&
            selection.Layout.Banks.Any(bank => bank.Id == "b-bank" && bank.Start == delta) &&
            selection.Layout.Regions.TryGetValue("a-bank", out IcRegion? a) && a.Origin == "map" &&
            a.Range == new ByteRange(0, delta) &&
            selection.Layout.Regions.TryGetValue("b-bank", out IcRegion? b) && b.Origin == "map" && b.Space == a.Space &&
            b.Range == new ByteRange(delta, delta), "manifest.banks");
        RequireManifest(selection, declaration.MayRead.Length == 1 &&
            IcRuleRanges.Resolve(selection.Layout, declaration.MayRead[0]) == stage, "manifest.read-range");
        IcAddressedRange[] writes = [.. declaration.MayWrite.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint))];
        RequireManifest(selection, writes.SequenceEqual(BankReferenceAdmission.PartialFinalizerWriteRanges(delta)
            .Select(range => new IcAddressedRange(stage.Space, range))), "manifest.write-ranges");
        RequireManifest(selection, declaration.Artifacts.Length == 2, "manifest.artifacts");
        for (int index = 0; index < declaration.Artifacts.Length; index++)
        {
            IcToolArtifact artifact = declaration.Artifacts[index];
            RequireManifest(selection, artifact.Id == (index == 0 ? "a-bank" : "b-bank") && artifact.Basename is null &&
                IcRuleRanges.Resolve(selection.Layout, artifact.From) == new IcAddressedRange(
                    CompositionAddressSpaceIds.OutputImage,
                    new ByteRange(checked((index * delta) + strip), checked(delta - strip))), "manifest.artifacts");
        }
    }

    // Closed native compatibility geometry: the Combiner header sits at BankReferenceAdmission.PartialTpStart.
    private static long StagedBankStrip(IcRuleSelection selection)
    {
        long strip = selection.Layout.Banks.FirstOrDefault(static bank => bank.Id == "a-bank")?.TpCodeRegion is { } code &&
            selection.Layout.Regions.TryGetValue(code, out IcRegion? region)
            ? region.Range.Start - BankReferenceAdmission.PartialTpStart
            : -1;
        RequireManifest(selection, strip >= 0, "manifest.banks");
        return strip;
    }

    private static void RequireManifest(IcRuleSelection selection, bool condition, string subject)
    {
        if (!condition)
        {
            throw selection.Error(IcFileErrorCode.InvalidField, subject);
        }
    }
}
