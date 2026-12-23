using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    private async ValueTask<BoundInputs> ReadInputsAsync(
        CompositionRunRequest request,
        CancellationToken cancellationToken)
    {
        Dictionary<string, byte[]> inputBytes = new(StringComparer.Ordinal);
        Dictionary<string, CompiledInputArtifactInspectionResult> inspections = new(StringComparer.Ordinal);
        Dictionary<string, ArtifactReadSnapshot> artifactSnapshots = new(StringComparer.Ordinal);
        List<InputArtifactSummary> inputSummaries = [];
        List<InputDiagnosticIssue> inputDiagnosticIssues = [];
        List<CompositionOutputNameIssueCause> inputIssueCauses = [];
        List<CompositionIssue> issues = ValidateArtifactBindings(request);
        List<CompositionIssue> advisoryIssues = [];
        if (issues.Count > 0)
        {
            return new BoundInputs(inputBytes, inputSummaries, issues, [],
                CreateSkippedInputLoadValidations(request.CompiledComposition), inputDiagnosticIssues, inputIssueCauses);
        }

        foreach (string addressSpaceId in request.CompiledComposition.Plan.RequiredInputAddressSpaceIds)
        {
            if (IsPrivateBankReference(request.CompiledComposition, addressSpaceId))
            {
                continue;
            }
            if (!request.ArtifactBindings.TryGetValue(addressSpaceId, out InputArtifactBinding? binding))
            {
                issues.Add(new CompositionIssue("input.binding.missing",
                    $"No artifact binding was supplied for required address space '{addressSpaceId}'."));
                continue;
            }

            await TryReadBindingAsync(binding, request.CompiledComposition, inputBytes, inputSummaries,
                artifactSnapshots, inspections, issues, cancellationToken).ConfigureAwait(false);
        }

        VerifiedBankReferenceInputs.Add(request.CompiledComposition, inputBytes, issues);
        ValidateInputLengths(request.CompiledComposition, inputBytes, inspections, issues, inputDiagnosticIssues, inputIssueCauses);
        if (issues.Count == 0)
        {
            foreach (CompiledInputSpaceBinding binding in request.CompiledComposition.V2Details.InputContract.SpaceBindings)
            {
                if (!inspections.TryGetValue(binding.AddressSpaceId, out CompiledInputArtifactInspectionResult? inspection) ||
                    inspection.Tp is null)
                {
                    continue;
                }

                if (inspection.AdmissionIssue is { } countIssue)
                {
                    issues.Add(countIssue);
                    inputIssueCauses.Add(CompositionOutputNameIssueCause.FromInput(
                        countIssue, binding.SlotId, inspection.DiagnosticEvidence?.AddressSpaceId ?? binding.AddressSpaceId,
                        inspection.DiagnosticEvidence?.SourceRange));
                }

                advisoryIssues.AddRange(inspection.Findings
                    .Where(static finding => finding.Issue?.Code == FirmwareConfigMetadataReader.FallbackNoticeCode)
                    .Select(static finding => finding.Issue!));
            }
        }

        List<InputLoadValidationEvaluation> inputLoadValidations =
            issues.Count == 0
                ? EvaluateInputLoad(request.CompiledComposition, inputBytes, inspections.Values)
                : CreateSkippedInputLoadValidations(request.CompiledComposition);
        advisoryIssues.AddRange(inputLoadValidations
            .Where(static evaluation =>
                evaluation.Issue is { Severity: not CompositionIssueSeverity.Error })
            .Select(static evaluation => evaluation.Issue!));
        issues.AddRange(inputLoadValidations
            .Where(static evaluation =>
                evaluation.Issue is { Severity: CompositionIssueSeverity.Error })
                .Select(static evaluation => evaluation.Issue!));
        inputDiagnosticIssues.AddRange(inputLoadValidations
            .Where(static evaluation => evaluation is { Issue: not null, DiagnosticEvidence: not null })
            .Select(evaluation => new InputDiagnosticIssue(
                ResolveSlotId(request.CompiledComposition, evaluation.DiagnosticEvidence!.AddressSpaceId),
                evaluation.Issue!,
                evaluation.DiagnosticEvidence!)));
        inputIssueCauses.AddRange(inputDiagnosticIssues.Select(static diagnostic => CompositionOutputNameIssueCause.FromInput(
            diagnostic.Issue, diagnostic.SlotId, diagnostic.Evidence.AddressSpaceId, diagnostic.Evidence.SourceRange)));
        if (issues.Count == 0)
        {
            ValidateAbMergeTopologyMetadata(request, inspections, issues);
        }

        return new BoundInputs(inputBytes, inputSummaries, issues, advisoryIssues,
            inputLoadValidations, inputDiagnosticIssues, inputIssueCauses);
    }

    private static void ValidateInputLengths(
        CompiledComposition composition,
        Dictionary<string, byte[]> inputBytes,
        Dictionary<string, CompiledInputArtifactInspectionResult> inspections,
        List<CompositionIssue> issues,
        List<InputDiagnosticIssue> inputDiagnosticIssues,
        List<CompositionOutputNameIssueCause> inputIssueCauses)
    {
        V2CompiledCompositionDetails details = composition.V2Details;
        if (details.Provenance.Context is LogicalOutputV2CompilationContext)
        {
            Dictionary<string, AddressSpace> addressSpaces = composition.Plan.AddressSpaces.ToDictionary(
                static addressSpace => addressSpace.AddressSpaceId,
                StringComparer.Ordinal);
            foreach (CompiledInputSpaceBinding binding in details.InputContract.SpaceBindings)
            {
                if (!inputBytes.TryGetValue(binding.AddressSpaceId, out byte[]? bytes) ||
                    bytes.LongLength == addressSpaces[binding.AddressSpaceId].Length)
                {
                    continue;
                }

                CompositionIssue issue = new(
                    CompositionIssueCodes.InputAddressSpaceLengthMismatch,
                    $"Input bytes for logical binding '{binding.AddressSpaceId}' must exactly match its compiled length (actual {bytes.LongLength} bytes, expected {addressSpaces[binding.AddressSpaceId].Length} bytes).",
                    bytes.LongLength < addressSpaces[binding.AddressSpaceId].Length ? null : binding.AddressSpaceId);
                issues.Add(issue);
                inputIssueCauses.Add(CompositionOutputNameIssueCause.FromInput(issue, binding.SlotId, binding.AddressSpaceId,
                    CompiledInputArtifactInspectionService.CreateLengthMismatchEvidence(
                        binding.AddressSpaceId,
                        bytes.LongLength,
                        addressSpaces[binding.AddressSpaceId].Length)?.SourceRange));
            }

            return;
        }

        foreach (CompiledInputSpaceBinding binding in details.InputContract.SpaceBindings)
        {
            if (!inspections.TryGetValue(binding.AddressSpaceId, out CompiledInputArtifactInspectionResult? inspection) ||
                inspection.AcceptedSnapshotRange is not null)
            {
                continue;
            }

            CompiledInputSlotRequirement slot = details.InputContract.Slots.Single(slot => slot.SlotId == binding.SlotId);
            if (slot.Normalization is not CompiledNoInputNormalization)
            {
                // CtrlRAM truncation and short-section handling belong to the engine.
                continue;
            }

            string id = binding.AddressSpaceId;
            long actual = inspection.ActualLength;
            long end = inspection.RequiredEndExclusive;
            string message = slot.LengthRequirement switch
            {
                CompiledExactBytesInputLengthRequirement =>
                    $"Input bytes for address space '{id}' must exactly match the compiled length (actual {actual} bytes, expected {end} bytes).",
                CompiledExactResolvedMapCapacityInputLengthRequirement =>
                    $"Input bytes for address space '{id}' must exactly match the resolved-map capacity (actual {actual} bytes, expected {end} bytes).",
                CompiledSourceViewCoverageInputLengthRequirement { RequiredEndExclusive: not null } =>
                    $"Input bytes for address space '{id}' end at 0x{actual:X}, before required end 0x{end:X}; no padding is authorized.",
                CompiledSourceViewCoverageInputLengthRequirement { MaximumBytes: { } maximum } when inspection.DiagnosticEvidence is null =>
                    $"Input bytes for address space '{id}' exceed the 256 KiB maximum (actual {actual} bytes, maximum {maximum} bytes).",
                _ => $"Input bytes for address space '{id}' end at 0x{actual:X}, before the final compiled source read at " +
                    $"0x{end:X}; select a section or compatible FlashCode that covers the complete source view.",
            };
            CompositionIssue issue = new(inspection.IssueCode, message, inspection.IssueOperationId);
            issues.Add(issue);
            if (slot.LengthRequirement is CompiledSourceViewCoverageInputLengthRequirement &&
                inspection.DiagnosticEvidence is { } evidence)
            {
                inputDiagnosticIssues.Add(new InputDiagnosticIssue(binding.SlotId, issue, evidence));
            }
            else
            {
                inputIssueCauses.Add(CompositionOutputNameIssueCause.FromInput(
                    issue, binding.SlotId, id, inspection.DiagnosticEvidence?.SourceRange));
            }
        }
    }

    private static List<CompositionIssue> ValidateArtifactBindings(CompositionRunRequest request)
    {
        var addressSpaces = request.CompiledComposition.Plan.AddressSpaces.ToDictionary(
            addressSpace => addressSpace.AddressSpaceId,
            StringComparer.Ordinal);
        List<CompositionIssue> issues = [];
        foreach (InputArtifactBinding binding in request.ArtifactBindings.Values.OrderBy(
                     binding => binding.AddressSpaceId,
                     StringComparer.Ordinal))
        {
            if (!addressSpaces.TryGetValue(binding.AddressSpaceId, out AddressSpace? addressSpace))
            {
                issues.Add(new CompositionIssue(
                    CompositionIssueCodes.InputAddressSpaceUnknown,
                    $"Artifact binding '{binding.BindingId}' targets undeclared address space '{binding.AddressSpaceId}'.",
                    binding.AddressSpaceId));
            }
            else if (addressSpace.Mutability == AddressSpaceMutability.Mutable)
            {
                issues.Add(new CompositionIssue(
                    CompositionIssueCodes.InputMutableAddressSpaceNotAllowed,
                    $"Artifact binding '{binding.BindingId}' targets engine-owned mutable address space '{binding.AddressSpaceId}'.",
                    binding.AddressSpaceId));
            }
        }

        return issues;
    }

    private async ValueTask TryReadBindingAsync(
        InputArtifactBinding binding,
        CompiledComposition composition,
        Dictionary<string, byte[]> inputBytes,
        List<InputArtifactSummary> inputSummaries,
        Dictionary<string, ArtifactReadSnapshot> artifactSnapshots,
        Dictionary<string, CompiledInputArtifactInspectionResult> inspections,
        List<CompositionIssue> issues,
        CancellationToken cancellationToken)
    {
        try
        {
            byte[] buffer;
            string sha256;
            if (artifactSnapshots.TryGetValue(binding.ArtifactId, out ArtifactReadSnapshot? snapshot))
            {
                buffer = [.. snapshot.Bytes];
                sha256 = snapshot.Sha256;
            }
            else
            {
                ReadOnlyMemory<byte> bytes = await _artifactReader
                    .ReadAsync(binding.ArtifactId, cancellationToken)
                    .ConfigureAwait(false);
                buffer = bytes.ToArray();
                sha256 = CanonicalSha256.Compute(buffer);
                artifactSnapshots.Add(binding.ArtifactId, new ArtifactReadSnapshot(buffer, sha256));
            }

            if (binding.AcceptedContentStamp is { } acceptedStamp &&
                acceptedStamp != new FileStamp(buffer.LongLength, sha256))
            {
                issues.Add(new CompositionIssue(
                    CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch,
                    $"Artifact binding '{binding.BindingId}' no longer matches its accepted length and SHA-256.",
                    binding.AddressSpaceId));
                return;
            }

            byte[] payload = binding.PayloadStamp is { } accepted ? buffer[..checked((int)accepted.AcceptedLength)] : buffer;
            bool reportSnapshot = ReportsExecutionSnapshot(composition, binding.AddressSpaceId);
            CompiledInputArtifactInspectionResult? inspection = binding.InspectionFor(composition) ??
                (reportSnapshot ? CompiledInputArtifactInspectionService.Inspect(composition, binding.AddressSpaceId, payload) : null);
            if (inspection is { PayloadStamp: null } && binding.PayloadStamp is not null)
            {
                inspection = inspection.ForSource(new FileStamp(buffer.LongLength, sha256));
            }
            if (inspection is not null)
            {
                inspections.Add(binding.AddressSpaceId, inspection);
            }
            inputBytes.Add(binding.AddressSpaceId, payload);

            inputSummaries.Add(new InputArtifactSummary(
                binding.AddressSpaceId,
                binding.BindingId,
                buffer.LongLength,
                sha256,
                binding.OriginalFileName,
                reportSnapshot ? inspection?.ExecutionSnapshot : null)
            {
                ObservedVersions = composition.V2Details.OutputNamingRequirement.IsAbFlashCode
                    ? CompiledInputArtifactObservationService.Observe(
                        composition, binding.AddressSpaceId, payload, inspection).Versions
                    : [],
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            issues.Add(new CompositionIssue(
                CompositionPlanningIssueCodes.InputArtifactReadFailed,
                $"Unable to read artifact binding '{binding.BindingId}' ({exception.GetType().Name}).",
                binding.AddressSpaceId));
        }
    }

    private static bool ReportsExecutionSnapshot(CompiledComposition composition, string addressSpaceId)
    {
        V2CompiledCompositionDetails details = composition.V2Details;
        if (details.Provenance.Context is LogicalOutputV2CompilationContext)
        {
            return false;
        }

        CompiledInputSpaceBinding? space = details.InputContract.SpaceBindings.SingleOrDefault(
            binding => binding.AddressSpaceId == addressSpaceId);
        // A bounded CtrlRAM replacement can have an authoring inspection without a report prefix.
        return space is not null && details.InputContract.Slots.Single(slot => slot.SlotId == space.SlotId)
            .LengthRequirement is CompiledSourceViewCoverageInputLengthRequirement or
                CompiledExactBytesInputLengthRequirement or CompiledExactResolvedMapCapacityInputLengthRequirement;
    }

    private static string ResolveSlotId(CompiledComposition composition, string addressSpaceId)
    {
        return composition.V2Details.InputContract.SpaceBindings.Single(binding =>
            StringComparer.Ordinal.Equals(binding.AddressSpaceId, addressSpaceId)).SlotId;
    }

    private sealed record ArtifactReadSnapshot(byte[] Bytes, string Sha256);
}
