// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInCtrlRamAuthoringAdapter
{
    public AbReferenceValidation ValidateAbReference(CompiledComposition layout, ReadOnlyMemory<byte> reference)
    {
        return _firmwareSource.ValidateAbReference(layout, reference);
    }

    public CapabilityRouteResolutionResult ResolveAbReferenceRoute(string icId, string number)
    {
        BuiltInFirmwareSourceResult<CapabilityRouteIdentity> result = _firmwareSource.ResolveAbReferenceRoute(icId, number);
        return result is BuiltInFirmwareSourceResult<CapabilityRouteIdentity>.Available available
            ? _catalog.ResolveDynamicRoute(available.Value.RouteId)
            : new(null, new CapabilityCatalogIssue(CapabilityCatalogIssueCodes.RouteUnavailable,
                "AB DP/CtrlRAM Replace has no trusted Single or Cascade candidate for this selection."));
    }

    private CtrlRamAuthoringCompilation ResolveAb(string icId, string number,
        IReadOnlyDictionary<string, string> slotPaths, AbCtrlRamDraftState draft,
        IReadOnlyDictionary<string, byte[]>? captured,
        CtrlRamCompilationPurpose purpose = CtrlRamCompilationPurpose.Execution)
    {
        Dictionary<string, string> expected = new(StringComparer.Ordinal);
        CapabilityRouteResolutionResult available = ResolveAbReferenceRoute(icId, number);
        if (!available.Succeeded)
        {
            return Failed(CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported, available.Issue!.Message);
        }

        // Capture once at this host boundary. Every local adapter call receives this dictionary.
        Dictionary<string, byte[]> inputs = captured is null
            ? slotPaths.Select(pair => (pair.Key, Bytes: BuiltInFirmwareInspection.TryReadFirmwareImage(pair.Value)))
                .Where(static pair => pair.Bytes is not null)
                .ToDictionary(static pair => pair.Key, static pair => pair.Bytes!, StringComparer.Ordinal)
            : captured.ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        if (!inputs.TryGetValue(CompositionSlotIds.ReplaceBase, out byte[]? bytes) ||
            !slotPaths.TryGetValue(CompositionSlotIds.ReplaceBase, out string? path))
        {
            return Failed(CompositionPlanningIssueCodes.InputMissing, "AB Reference BIN is required.");
        }
        expected.Add(CompositionAddressSpaceIds.ReferenceBase, ProtectedPathGuard.CombineFullPath(".", path));
        (VendorFooterReadResult payload, VendorFooterIntent? intent) = ReadBaseFooter(icId, bytes);
        if (payload.Issue is { } footerIssue)
        {
            return new(null, expected, [footerIssue]);
        }
        if (intent is not null && payload.PayloadRange is { } payloadRange)
        {
            bytes = bytes.AsSpan(0, checked((int)payloadRange.Length)).ToArray();
        }
        try
        {
            FirmwareArtifactPayload referencePayload = new(CompositionAddressSpaceIds.ReferenceBase, bytes);
            BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> result =
                _firmwareSource.ReadAbCtrlRamRoute(available.Route!.Identity, referencePayload);
            if (result is BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused)
            {
                return new(null, expected, result.GetIssues());
            }
            BuiltInAbCtrlRamRoute route = result.Require();
            CompiledComposition layout = route.Layout;
            List<V2RuntimeReferenceBankReplaceRequest> requests = [];
            Dictionary<string, LegacyCombinerPostbuildCommandPlan> plans = new(StringComparer.Ordinal);
            List<CompositionIssue> advisories = [];
            FirmwareImageMap resolvedMap = layout.V2Details.Provenance.PhysicalContext is IcPhysicalMapCompilationContext { MetadataMap: { } icMap }
                ? icMap : layout.V2Details.Provenance.ResolvedMap.ImageMap;
            (string Id, long Start, long Capacity)[] bankViews =
                [.. resolvedMap.Regions.Where(static region => region.RegionId is "a-bank" or "b-bank")
                    .Select(static region => (region.RegionId, region.Range.Start, region.Range.Length))];
            if (bankViews.Length == 0)
            {
                bankViews = [.. resolvedMap.RegionSets.SelectMany(static set => set.RegionInstances)
                    .Where(static instance => instance.InstanceId is "a-bank" or "b-bank")
                    .Select(static instance => (instance.InstanceId, instance.BaseOffset, instance.Template.Capacity))];
            }
            foreach ((string bankId, long bankStart, long bankCapacity) in bankViews.Where(bank =>
                         (bank.Id == "a-bank" && draft.Banks != AbCtrlRamBankSelection.B) ||
                         (bank.Id == "b-bank" && draft.Banks != AbCtrlRamBankSelection.A)))
            {
                ByteRange range = new(checked(bankStart + route.LocalBankRange.Start),
                    route.LocalBankRange.Length);
                if (range.EndExclusive > bytes.LongLength ||
                    route.LocalBankRange.EndExclusive > bankCapacity)
                {
                    return Failed(CompositionIssueCodes.InputAddressSpaceLengthMismatch, $"{bankId}: invalid canonical bank range.");
                }
                byte[] slice = bytes.AsSpan(checked((int)range.Start), checked((int)range.Length)).ToArray();
                inputs[CompositionSlotIds.ReplaceBase] = slice;
                CtrlRamReplaceRunContext local = CreateCtrlRamReplaceRunContext(_firmwareSource, _projection, icId, number, slotPaths,
                    bankId == "a-bank" ? draft.AVersion : draft.BVersion, inputs, purpose);
                if (local.ValidationIssues.Count != 0)
                {
                    Dictionary<CompositionIssue, CompositionIssue> issues = local.ValidationIssues.ToDictionary(
                        static issue => issue, issue => new CompositionIssue(issue.Code, $"{bankId}: {issue.Message}", issue.OperationId, issue.Severity,
                            arguments: issue.Arguments is [{ } reason] ? [reason, bankId] : issue.Arguments));
                    return new(null, expected, local.ValidationIssues.Select(issue => issues[issue]), local.Findings.Select(finding =>
                    {
                        InputDiagnosticEvidence? evidence = finding.DiagnosticEvidence is { AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase } localEvidence
                            ? localEvidence.TranslateSource(CompositionAddressSpaceIds.ReferenceBase, range.Start, bytes.LongLength)
                            : finding.DiagnosticEvidence;
                        return finding with
                        {
                            Identity = finding.Identity with { SourceRange = evidence?.SourceRange },
                            DiagnosticEvidence = evidence,
                            Issue = issues[finding.Issue!],
                        };
                    }));
                }
                foreach ((string key, string value) in CreateExpectedPaths(local, slotPaths))
                {
                    expected[key] = value;
                }
                LegacyCombinerPostbuildCommandPlan plan = local.CommandPlan!;
                requests.Add(new(bankId, CreateCompileRequest(local,
                    new TopologySelection(plan.TopologyCount, plan.Selector.Token, TopologySelectionSource.Requested, "ic-number"),
                    new FirmwareArtifactPayload(CompositionAddressSpaceIds.ReferenceBase, slice))));
                plans.Add(bankId, plan);
                advisories.AddRange(local.AdvisoryIssues);
            }
            int nativeCount = route.NativeCount;
            if (plans.Values.Any(plan => plan.TopologyCount != nativeCount))
            {
                return Failed("input.bank-reference.count",
                    $"AB native IC count Read {nativeCount} does not match the selected CtrlRAM topology.");
            }
            BuiltInFirmwareSourceResult<CompiledComposition> compilation = route.Compile(requests);
            if (compilation is BuiltInFirmwareSourceResult<CompiledComposition>.Refused)
            {
                return new(null, expected, compilation.GetIssues());
            }
            CompiledComposition compiled = compilation.Require();
            compiled = purpose == CtrlRamCompilationPurpose.InputInspection
                ? compiled.RestrictToInputInspection()
                : compiled;
            ResolvedCapability capability = available.Route!.BindCompilation(compiled,
                runtimeReferenceProof: RuntimeReferenceCompilationProof.CreateBankReplace(compiled, plans))
                .BindCtrlRamExecutionPlan(new AcceptedCtrlRamExecutionPlan(IcNumberSelection.FromToken(number), draft, advisories));
            return new(capability, expected, []);
        }
        catch (CompilationContextRefusalException exception)
        {
            return Failed(exception.Code, exception.Message);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or InvalidOperationException or OverflowException)
        {
            return Failed(CompositionIssueCodes.BankReferenceInvalid, exception.Message);
        }

        CtrlRamAuthoringCompilation Failed(string code, string message)
        {
            return new(null, expected, [new CompositionIssue(code, message, CompositionSlotIds.ReplaceBase)]);
        }
    }
}
