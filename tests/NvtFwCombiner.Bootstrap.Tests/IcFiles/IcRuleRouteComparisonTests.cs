// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Accounts for every canonical route while comparing the two compiled plan contracts.</summary>
public sealed partial class IcRuleRouteComparisonTests(ITestOutputHelper output)
{
    /// <summary>Verifies every canonical route is accounted for and at least one CtrlRAM route is compared.</summary>
    [Fact]
    public void EveryCanonicalRouteHasAnExplicitComparisonOrBlocker()
    {
        CanonicalCapabilityPolicySnapshot policy = BuiltInCanonicalCapabilityPolicy.Load();
        ImmutableArray<IcRuleInventoryRoute> inventory = IcRuleRouteComparisonFixture.LoadRoutes();
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();

        Assert.Equal(94, policy.Routes.Count);
        Assert.Equal(94, inventory.Length);
        Assert.Equal(94, inventory.Select(static route => route.RouteId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(policy.Routes.Select(static route => route.Identity.RouteId).Order(StringComparer.Ordinal),
            inventory.Select(static route => route.RouteId).Order(StringComparer.Ordinal));

        Dictionary<string, CapabilityRouteIdentity> identities = policy.Routes.ToDictionary(
            static route => route.Identity.RouteId, static route => route.Identity, StringComparer.Ordinal);
        int compared = 0;
        int ctrlRamCompared = 0;
        foreach (IcRuleInventoryRoute route in inventory.OrderBy(static route => route.RouteId, StringComparer.Ordinal))
        {
            if (route.Selections.IsEmpty)
            {
                output.WriteLine($"{route.RouteId} | BLOCKED | no owner-inventory selections");
                continue;
            }

            List<string> statuses = [];
            foreach (IcRuleInventorySelection selection in route.Selections)
            {
                IcRuleRouteComparisonResult result;
                try
                {
                    result = CompareSelection(catalog, identities[route.RouteId], route, selection);
                }
                catch (Exception error) when (error is InvalidDataException or InvalidOperationException or
                    ArgumentException or KeyNotFoundException or OverflowException or IcBindingException)
                {
                    // One malformed route is reported without hiding the other 93 route dispositions.
                    result = new IcRuleRouteComparisonResult("BLOCKED", false,
                        $"comparison fixture: {error.GetType().Name}: {error.Message}");
                }
                if (result.Compared)
                {
                    compared++;
                    if (route.Workflow.StartsWith("ctrlram-replace", StringComparison.Ordinal))
                    {
                        ctrlRamCompared++;
                    }
                }

                statuses.Add(result.Status);
                output.WriteLine($"{route.RouteId} | {selection.Binding} | {result.Status} | {result.Detail}");
            }

            output.WriteLine($"{route.RouteId} | {Aggregate(statuses)} | selections={statuses.Count}");
        }

        Assert.True(compared > 0, "At least one route must compile both the existing and IC-rule plans.");
        Assert.True(ctrlRamCompared > 0, "At least one CtrlRAM route must compile both plans; inspect the printed BLOCKED rows.");
    }

    private static string Aggregate(IReadOnlyList<string> statuses)
    {
        return statuses.All(static status => status == "PASS") ? "PASS" :
            statuses.Any(static status => status == "DIFF") ? "DIFF" : "BLOCKED";
    }

    private static IcRuleRouteComparisonResult CompareSelection(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity,
        IcRuleInventoryRoute route, IcRuleInventorySelection inventorySelection)
    {
        if (!route.Workflow.StartsWith("standard-merge", StringComparison.Ordinal) &&
            !route.Workflow.StartsWith("ctrlram-replace", StringComparison.Ordinal) &&
            !route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal) &&
            route.Workflow is not (ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                $"{route.Workflow} compiler family is outside the current typed IC-rule compiler.");
        }

        if (!catalog.Ics.ContainsKey(inventorySelection.File))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                $"owner inventory names missing IC source {inventorySelection.File}");
        }

        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, route.IcId,
            inventorySelection.Binding, inventorySelection.Facts);
        if (selected is IcFileResult<IcRuleSelection>.Failure selectionFailure)
        {
            return Block("IC-rule select", selectionFailure.Error);
        }

        IcRuleSelection rule = ((IcFileResult<IcRuleSelection>.Success)selected).Value;
        if (rule.Ic.SourcePath != inventorySelection.File || rule.Layout.Id != inventorySelection.Layout ||
            rule.Plan.Id != inventorySelection.Plan)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                $"owner inventory selection differs: {rule.Ic.SourcePath}/{rule.Layout.Id}/{rule.Plan.Id}");
        }

        if (route.Workflow.StartsWith("ctrlram-replace", StringComparison.Ordinal))
        {
            return CompareCtrlRam(catalog, identity, route, rule);
        }

        if (route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal))
        {
            return CompareAbMerge(catalog, identity, rule);
        }

        if (route.Workflow is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace)
        {
            return CompareGeneral(catalog, route, rule);
        }

        CompiledComposition existing;
        try
        {
            existing = CompileSelectedStandard(identity, rule);
        }
        catch (InvalidDataException error)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, $"existing compiler: {error.Message}");
        }

        ImmutableArray<IcResolvedInput> inputs = [.. existing.Plan.AddressSpaces
            .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))];
        IcRuleCompileRequest request = new(inputs, [], []);
        IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule, request);
        if (candidate is IcFileResult<IcCompiledRulePlan>.Failure compileFailure)
        {
            return Block("IC-rule compile", compileFailure.Error);
        }

        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)candidate).Value;
        ImmutableArray<PlanDifference> differences =
        [
            .. NeutralPlanComparison.Compare(existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareNaming(
                existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.V2Details.OutputNamingRequirement.AllowOverride,
                compiled.Naming.Template, !compiled.Naming.Locked),
        ];
        return new IcRuleRouteComparisonResult(differences.IsEmpty ? "PASS" : "DIFF", true,
            differences.IsEmpty ? "operation/address-space contracts and naming template/override equal" : string.Join("; ", differences.Select(
                static difference => $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")))
        {
            Projection = CompareContractProjection(existing, rule, compiled, request.Inputs),
        };
    }

    private static IcRuleRouteComparisonResult CompareCtrlRam(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleInventoryRoute inventory,
        IcRuleSelection rule)
    {
        if (!rule.Layout.Banks.IsEmpty)
        {
            return CompareBankReplace(catalog, identity, rule);
        }

        IcStep[] integritySteps = [.. rule.Plan.Pre.Concat(rule.Plan.Steps).Concat(rule.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, rule.Facts, step.Mark))];
        if (integritySteps.Length != 1 || integritySteps[0].Run is not { } run ||
            !catalog.Invocations.TryGetValue(run, out IcInvocation? invocation) ||
            invocation is not IcExternalInvocation declaration)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                "processor step or typed invocation is not unique");
        }

        if (declaration.Commands.Any(static command =>
            !command.Parameters.ArtifactOrder.IsEmpty || command.Parameters.BOffset is not null))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                "explicit artifact-order or b-offset has no equivalent nonbank legacy command field");
        }

        if (rule.Plan.UserMappings.IsEmpty)
        {
            return CompareFixedCtrlRam(catalog, identity, inventory, rule, declaration, run);
        }

        CanonicalCtrlRamDefinition? definition = CtrlRamV2RouteRegistry.All
            .SelectMany(CanonicalDynamicRouteInventory.CreateCtrlRamDefinitions)
            .FirstOrDefault(item => item.Identity.RouteId == identity.RouteId);
        if (definition is null)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "no exact existing CtrlRAM route definition");
        }

        if (!rule.Facts.TryGetValue("reference-base.length", out IcFactValue? sourceLength) ||
            !long.TryParse(sourceLength.Text, NumberStyles.None, CultureInfo.InvariantCulture, out long length) ||
            length <= 0 || length > int.MaxValue)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "missing valid reference-base.length owner fact");
        }

        BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[definition.Route.BundleId];
        FirmwareFamilyResolutionDefinition family = bundle.GetFirmwareFamily(
            definition.Route.ProfileId, definition.Route.ProfileVersion);
        if (!TryBuildReference(family, definition.Map, checked((int)length), rule.Facts, out byte[] reference, out string blocker))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, blocker);
        }

        IcRegion? cRegion = rule.Plan.UserMappings.SelectMany(policy => policy.AllowedRegions)
            .Select(id => rule.Layout.Regions[id])
            .FirstOrDefault(static region => region.Kind == "ctrlram" && region.Owner == "tp" && region.Access == "explicit");
        FirmwareRegion? oldRegion = definition.Map.Regions.FirstOrDefault(region =>
            region.Kind == FirmwareRegionKind.CtrlRam && region.Owner == FirmwareRegionOwner.Tp &&
            region.Range.Contains(cRegion?.Range ?? new ByteRange(0, 1)));
        if (cRegion is null || oldRegion is null)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                "no common TP-owned explicit CtrlRAM mapping region in both declarations");
        }

        const int mappedLength = 2;
        if (cRegion.Range.Length < mappedLength)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "TP CtrlRAM mapping region is shorter than two bytes");
        }

        ExplicitMapping mapping = new("route-comparison-ctrlram", 1, ExplicitMappingOperationKind.ReplaceRange,
            "ctrlram-source-1", new ByteRange(0, mappedLength), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(cRegion.Range.Start, mappedLength), OverlapPolicy.Reject, 1,
            "Synthetic route comparison mapping");
        V2ExplicitMappingInputBinding[] bindings =
        [
            new("reference-base", "reference-base", length),
            new("ctrlram-source-1", "ctrlram-source", mappedLength),
        ];
        LegacyCombinerPostbuildProfile profile = BuiltInPostbuildProfileCatalog.GetProfiles(inventory.IcId)
            .First(item => item.ProcessorId == definition.Route.Key.PostbuildProcessorId);
        int count = rule.Facts.TryGetValue("ic-count", out IcFactValue? countFact)
            ? checked((int)IcRuleSelector.ParseInteger(countFact)) : definition.Selector.MinimumCount;
        LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(definition.Selector, count);
        V2RuntimeReferenceReplacePostbuildPolicy? placement =
            IcRuleRouteComparisonFixture.CreatePlacementPolicy(declaration, profile, count);
        if (command.Commands.SelectMany(static item => item.Blocks).Any(static block =>
            block.SourceKind != LegacyCombinerBlockSourceKind.FirmwareImage && block.StagedArtifactId is null))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                "legacy nonfirmware block has no declared staged artifact ID for source-space comparison");
        }

        ByteRange[] stagedTargetRanges = [.. LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks(command)
            .Select(static block => block.FirmwareRange)];
        ExternalProcessorWriteRangeSection[] writeSections =
        [
            .. LegacyCombinerPostbuildPlanCompiler.GetAllowedWriteRangeSectionsForStagedSources(
                command, definition.Map.CapacityBytes, stagedTargetRanges, stagedTargetRanges),
        ];
        V2CompositionPlanCompileResult old = bundle.CompileRuntimeReferenceReplace(
            definition.Route.ProfileId, definition.Route.ProfileVersion, inventory.IcId,
            ExperienceIds.CtrlRamReplace,
            new TopologySelection(count, count == 1 ? "single" : "cascade",
                TopologySelectionSource.Requested, "ic-number"),
            [new FirmwareArtifactPayload("reference-base", reference)],
            new V2RuntimeReferenceReplaceCompileRequest(bindings, [mapping],
                postbuildPolicy: placement,
                postbuildWriteRangeSections: writeSections,
                processorProtocolPlan: command.ProtocolPlan,
                sourceEnvelope: length > definition.Map.CapacityBytes
                    ? ProductReferenceEnvelope(inventory.IcId, definition.Map.CapacityBytes) : null));
        if (old.CompiledComposition is null)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                "existing CtrlRAM compiler: " + string.Join("; ", old.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        }

        CompiledComposition existing = old.CompiledComposition;
        if (existing.V2Details.Provenance.ResolvedMap.ImageMap.MapId != definition.Map.MapId)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                $"existing compiler selected map {existing.V2Details.Provenance.ResolvedMap.ImageMap.MapId}, expected {definition.Map.MapId}");
        }

        CompositionOperation[] processorOperations = [.. existing.Plan.OrderedOperations
            .Where(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor)];
        if (processorOperations.Length != 1)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "processor operation or typed invocation is not unique");
        }

        ExternalProcessorInvocation oldProcessor = processorOperations[0].ExternalProcessorInvocation!;
        ImmutableArray<PlanDifference> toolDifferences =
        [
            .. CompareToolCommandFacts(rule.Layout, declaration, command.Commands, profile.ProcessorId),
            .. CompareSourceCheckFacts(rule.Layout,
                profile.DiffDlmPolicy is { } diffPolicy && diffPolicy.AppliesTo(count) ? diffPolicy : null, count),
        ];
        IcResolvedProcessor resolution = new(oldProcessor.ProcessorId, oldProcessor.ToolBindingId,
            command.ProtocolPlan, processorOperations[0].OverlapPolicy, placement)
        {
            WriteSections = [.. oldProcessor.AllowedWriteRangeSections],
            Assertions = [.. oldProcessor.OutputAssertions],
        };
        IcRuleCompileRequest request = new(
            [new IcResolvedInput("reference-base", "reference-base", length),
             new IcResolvedInput("ctrlram-source-1", "ctrlram-source", mappedLength)],
            [mapping], ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(run, resolution));
        IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule, request);
        if (candidate is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return Block("IC-rule compile", failure.Error);
        }

        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)candidate).Value;
        AssertEnvelopeMetadata(existing, compiled);
        ImmutableArray<PlanDifference> differences =
        [
            .. toolDifferences,
            .. NeutralPlanComparison.Compare(existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareNaming(
                existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.V2Details.OutputNamingRequirement.AllowOverride,
                compiled.Naming.Template, !compiled.Naming.Locked),
        ];
        return new IcRuleRouteComparisonResult(differences.IsEmpty ? "PASS" : "DIFF", true,
            differences.IsEmpty ? "operation/address-space contracts, naming template/override and declared tool commands equal; shared resolved host protocol" : string.Join("; ", differences.Select(
                static difference => $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")))
        {
            Projection = CompareContractProjection(existing, rule, compiled, request.Inputs),
        };
    }

    private static bool TryBuildReference(
        FirmwareFamilyResolutionDefinition family, FirmwareImageMap map, int length,
        ImmutableDictionary<string, IcFactValue> facts, out byte[] reference, out string blocker,
        string artifactBindingId = "reference-base")
    {
        reference = new byte[length];
        blocker = string.Empty;
        FirmwareMetadataStructure[] structures = [.. family.GetStructuresForMap(map.MapId)
            .Where(structure => structure.ArtifactBindingId == artifactBindingId)];
        foreach (FirmwareMetadataStructure structure in structures)
        {
            long start;
            switch (structure.Locator)
            {
                case FirmwareAbsoluteRangeLocator absolute:
                    start = absolute.Range.Range.Start;
                    break;
                case FirmwareRegionRelativeLocator relative:
                    FirmwareRegion? region = map.Regions.FirstOrDefault(item => item.RegionId == relative.RegionId);
                    if (region is null)
                    {
                        blocker = $"missing declared region {relative.RegionId} for {structure.StructureId}";
                        return false;
                    }

                    start = checked(region.Range.Start + relative.Offset);
                    break;
                case FirmwareMarkerRelativeLocator marker:
                    // A synthetic marker is placed inside the selected profile's bounded search range.
                    long markerStart = marker.SearchRange.Range.EndExclusive - marker.MarkerBytes.Bytes.Length;
                    if (markerStart < marker.SearchRange.Range.Start || markerStart < 0 ||
                        markerStart + marker.MarkerBytes.Bytes.Length > length)
                    {
                        blocker = $"marker search range exceeds synthetic reference for {structure.StructureId}";
                        return false;
                    }

                    marker.MarkerBytes.Bytes.CopyTo(reference.AsSpan(checked((int)markerStart)));
                    start = checked(markerStart + marker.ResultOffset);
                    break;
                default:
                    blocker = $"unsupported metadata locator for {structure.StructureId}";
                    return false;
            }

            if (start < 0 || start + structure.LengthBytes > length)
            {
                blocker = $"resolved metadata range exceeds synthetic reference for {structure.StructureId}";
                return false;
            }

            foreach (FirmwareMetadataByteAssertion assertion in structure.Definition.Assertions)
            {
                for (int index = 0; index < assertion.Range.Length; index++)
                {
                    int at = checked((int)(start + assertion.Range.Start + index));
                    byte mask = assertion.MaskBytes.Bytes[index];
                    reference[at] = (byte)((reference[at] & ~mask) | assertion.ExpectedBytes.Bytes[index]);
                }
            }

            if (facts.TryGetValue("ic-count", out IcFactValue? countFact))
            {
                foreach (FirmwareMetadataField field in structure.Fields.Where(static field => field.FieldId == "chip-count"))
                {
                    reference[checked((int)(start + field.Range.Start))] =
                        checked((byte)IcRuleSelector.ParseInteger(countFact));
                }
            }

            if (facts.TryGetValue("fields.common-fw-version", out IcFactValue? versionFact))
            {
                string[] components = versionFact.Text.Split('.');
                if (components.Length != 3 || components.Any(static component =>
                    !byte.TryParse(component, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
                {
                    blocker = "fields.common-fw-version must have three unsigned byte components";
                    return false;
                }

                string[] fieldIds = structure.Fields.Any(static field => field.FieldId == "common-fw-major")
                    ? ["common-fw-major", "common-fw-minor", "common-fw-additional"]
                    : [CommonFirmwareVersionMetadata.MajorFieldId, CommonFirmwareVersionMetadata.MinorFieldId,
                        CommonFirmwareVersionMetadata.AdditionalFieldId];
                for (int index = 0; index < fieldIds.Length; index++)
                {
                    FirmwareMetadataField? field = structure.Fields.FirstOrDefault(item => item.FieldId == fieldIds[index]);
                    if (field is { WidthBytes: 1, Encoding: FirmwareMetadataEncoding.UnsignedInteger })
                    {
                        reference[checked((int)(start + field.Range.Start))] =
                            byte.Parse(components[index], NumberStyles.None, CultureInfo.InvariantCulture);
                    }
                }
            }
        }

        return true;
    }

    internal static ImmutableArray<PlanDifference> CompareToolCommandFacts(
        IcLayout layout, IcExternalInvocation declaration,
        IReadOnlyList<LegacyCombinerPostbuildCommand> legacyCommands, string legacyInvocationId)
    {
        List<NeutralValue> expected =
        [
            new("tool.invocationId", legacyInvocationId),
            new("tool.commandCount", legacyCommands.Count.ToString(CultureInfo.InvariantCulture)),
        ];
        List<NeutralValue> actual =
        [
            new("tool.invocationId", declaration.InvocationId),
            new("tool.commandCount", declaration.Commands.Length.ToString(CultureInfo.InvariantCulture)),
        ];
        for (int commandIndex = 0; commandIndex < legacyCommands.Count; commandIndex++)
        {
            LegacyCombinerPostbuildCommand command = legacyCommands[commandIndex];
            string path = $"tool.commands[{commandIndex}]";
            expected.Add(new NeutralValue(path + ".id", command.CommandId));
            expected.Add(new NeutralValue(path + ".family", command.Family switch
            {
                LegacyCombinerCommandFamily.MergeMode => "merge-mode",
                LegacyCombinerCommandFamily.NormalMode => "normal-mode",
                LegacyCombinerCommandFamily.NtBasedNormalMode => "ntbased-normal-mode",
                LegacyCombinerCommandFamily.CrcOnlyMode => "crc-only-mode",
                _ => command.Family.ToString(),
            }));
            expected.Add(new NeutralValue(path + ".mode", command.ModeArgument));
            expected.Add(new NeutralValue(path + ".crc", command.CrcArgument));
            expected.Add(new NeutralValue(path + ".blockCount", command.Blocks.Count.ToString(CultureInfo.InvariantCulture)));
            for (int blockIndex = 0; blockIndex < command.Blocks.Count; blockIndex++)
            {
                LegacyCombinerBlockArgument block = command.Blocks[blockIndex];
                string blockPath = $"{path}.blocks[{blockIndex}]";
                expected.Add(new NeutralValue(blockPath + ".sourceSpace", block.SourceKind ==
                    LegacyCombinerBlockSourceKind.FirmwareImage
                    ? CompositionAddressSpaceIds.OutputImage
                    : block.StagedArtifactId ?? throw new InvalidDataException(
                        "Nonfirmware block lacks a declared staged artifact ID.")));
                expected.Add(new NeutralValue(blockPath + ".sourceOffset", block.SourceOffset.ToString(CultureInfo.InvariantCulture)));
                expected.Add(new NeutralValue(blockPath + ".sourceLength", block.FirmwareRange.Length.ToString(CultureInfo.InvariantCulture)));
                expected.Add(new NeutralValue(blockPath + ".targetSpace", CompositionAddressSpaceIds.OutputImage));
                expected.Add(new NeutralValue(blockPath + ".target", block.FirmwareRange.ToString()));
            }
        }

        for (int commandIndex = 0; commandIndex < declaration.Commands.Length; commandIndex++)
        {
            IcToolCommand command = declaration.Commands[commandIndex];
            string path = $"tool.commands[{commandIndex}]";
            actual.Add(new NeutralValue(path + ".id", command.Id));
            actual.Add(new NeutralValue(path + ".family", command.Parameters.Family));
            actual.Add(new NeutralValue(path + ".mode", command.Parameters.Mode));
            actual.Add(new NeutralValue(path + ".crc", command.Parameters.Crc));
            actual.Add(new NeutralValue(path + ".blockCount", command.Blocks.Length.ToString(CultureInfo.InvariantCulture)));
            for (int blockIndex = 0; blockIndex < command.Blocks.Length; blockIndex++)
            {
                IcStep block = command.Blocks[blockIndex];
                string blockPath = $"{path}.blocks[{blockIndex}]";
                actual.Add(new NeutralValue(blockPath + ".sourceSpace", block.From!.Space));
                actual.Add(new NeutralValue(blockPath + ".sourceOffset",
                    IcRuleRanges.Resolve(layout, block.From!).Range.Start.ToString(CultureInfo.InvariantCulture)));
                actual.Add(new NeutralValue(blockPath + ".sourceLength",
                    IcRuleRanges.Resolve(layout, block.From!).Range.Length.ToString(CultureInfo.InvariantCulture)));
                actual.Add(new NeutralValue(blockPath + ".targetSpace", block.To!.Space));
                actual.Add(new NeutralValue(blockPath + ".target", IcRuleRanges.Resolve(layout, block.To!).Range.ToString()));
            }
        }

        return NeutralPlanComparison.CompareContractValues(expected, actual);
    }

    private static IcRuleRouteComparisonResult Block(string phase, IcFileError error)
    {
        return new IcRuleRouteComparisonResult("BLOCKED", false,
            $"{phase}: {error.Code} {error.SourcePath}:{error.Mark.Line} {error.Subject}");
    }

    private sealed record IcRuleRouteComparisonResult(string Status, bool Compared, string Detail)
    {
        internal IcContractProjectionComparisonResult? Projection { get; init; }
    }
}
