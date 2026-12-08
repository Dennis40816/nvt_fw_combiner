// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Accounts for every canonical route while comparing the two compiled plan contracts.</summary>
public sealed partial class IcRuleRouteComparisonTests(ITestOutputHelper output, IcRuleComparisonProducts products) : IDisposable
{
    private ITestOutputHelper CapturedOutput => output;

    private IcRuleComparisonProducts Products => products;

    /// <summary>Attaches cumulative fixture compile counts to each completed test's captured output.</summary>
    public void Dispose()
    {
        output.WriteLine(products.DescribeCompilationCounts());
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Verifies every canonical route is accounted for and at least one CtrlRAM route is compared.</summary>
        [Fact]
        public void EveryCanonicalRouteHasAnExplicitComparisonOrBlocker()
        {
            CanonicalCapabilityPolicySnapshot policy = Comparison.Products.Policy;
            ImmutableArray<IcRuleInventoryRoute> inventory = IcRuleRouteComparisonFixture.LoadRoutes();
            IcRuleCatalog catalog = Comparison.Products.Catalog;

            Assert.Equal(94, policy.Routes.Count);
            Assert.Equal(94, inventory.Length);
            Assert.Equal(94, inventory.Select(static route => route.RouteId).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(policy.Routes.Select(static route => route.Identity.RouteId).Order(StringComparer.Ordinal),
                inventory.Select(static route => route.RouteId).Order(StringComparer.Ordinal));

            Dictionary<string, CapabilityRouteIdentity> identities = policy.Routes.ToDictionary(
                static route => route.Identity.RouteId, static route => route.Identity, StringComparer.Ordinal);
            int compared = 0;
            int ctrlRamCompared = 0;
            List<string> failures = [];
            Dictionary<string, (string Status, string Reason)> declaredDifferences = ExpectedNonPassRows();
            foreach (IcRuleInventoryRoute route in inventory.OrderBy(static route => route.RouteId, StringComparer.Ordinal))
            {
                if (route.Selections.IsEmpty)
                {
                    Comparison.CapturedOutput.WriteLine($"{route.RouteId} | BLOCKED | no owner-inventory selections");
                    failures.Add(route.RouteId + " | BLOCKED | no owner-inventory selections");
                    continue;
                }

                List<string> statuses = [];
                foreach (IcRuleInventorySelection selection in route.Selections)
                {
                    IcRuleRouteComparisonResult result;
                    try
                    {
                        result = Comparison.CompareSelection(catalog, identities[route.RouteId], route, selection);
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
                    string row = $"{route.RouteId} | {selection.File} | {selection.Binding} | {selection.Layout} | {selection.Plan} | {result.Status} | {result.Detail}";
                    Comparison.CapturedOutput.WriteLine(row);
                    if (declaredDifferences.TryGetValue(route.RouteId, out (string Status, string Reason) declared) &&
                        !(route.IcId == "NT51951" && route.Workflow == ExperienceIds.StandardMerge && selection.Facts.ContainsKey("ldc-input")))
                    {
                        Assert.Equal(declared.Status, result.Status);
                        Assert.Equal(declared.Reason, result.Detail);
                    }
                    else if (result.Status != "PASS")
                    {
                        failures.Add(row);
                    }
                }

                Comparison.CapturedOutput.WriteLine($"{route.RouteId} | {Aggregate(statuses)} | selections={statuses.Count}");
            }

            Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
            Assert.Equal(inventory.Sum(static route => route.Selections.Length), compared);
            Assert.True(ctrlRamCompared > 0, "At least one CtrlRAM route must compile both plans; inspect the printed BLOCKED rows.");
        }
    }

    private static string Aggregate(IReadOnlyList<string> statuses)
    {
        return statuses.All(static status => status == "PASS") ? "PASS" :
            statuses.Any(static status => status == "DIFF") ? "DIFF" : "BLOCKED";
    }

    internal IcRuleRouteComparisonResult CompareSelection(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity,
        IcRuleInventoryRoute route, IcRuleInventorySelection inventorySelection, bool compareComposition = false,
        bool bindPublishedTemplate = false)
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

        if (identity.IcId == "NT51951" && identity.WorkflowId == ExperienceIds.StandardMerge && rule.Facts.ContainsKey("ldc-input"))
        {
            return CompareIndependentLdcTemplate(rule);
        }

        if (route.Workflow.StartsWith("ctrlram-replace", StringComparison.Ordinal))
        {
            return CompareCtrlRam(catalog, identity, route, rule, compareComposition: compareComposition);
        }

        if (route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal))
        {
            return CompareAbMerge(catalog, identity, rule);
        }

        if (route.Workflow is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace)
        {
            return CompareGeneral(catalog, route, rule, compareComposition);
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
            return Block("IC-rule compile", compileFailure.Error) with { V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan) };
        }

        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)candidate).Value;
        ImmutableArray<PlanDifference> differences =
        [
            .. NeutralPlanComparison.Compare(existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareValidations(existing.V2Details.Provenance.ValidationRequirements, compiled.Validations),
            .. NeutralPlanComparison.CompareNaming(
                existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.V2Details.OutputNamingRequirement.AllowOverride,
                compiled.Naming.Template, !compiled.Naming.Locked),
        ];
        return new IcRuleRouteComparisonResult(differences.IsEmpty ? "PASS" : "DIFF", true,
            differences.IsEmpty ? "operation/address-space contracts and naming template/override equal" : string.Join("; ", differences.Select(
                static difference => $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")))
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan),
            PublishedPlanFingerprint = bindPublishedTemplate
                ? NeutralPlanComparison.PublishedPlanFingerprint(identity.RouteId, existing.Plan, compiled.Plan) : null,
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

    internal sealed record IcRuleRouteComparisonResult(string Status, bool Compared, string Detail)
    {
        internal string? V2PlanFingerprint { get; init; }
        internal string? PublishedPlanFingerprint { get; init; }
        internal IcContractProjectionComparisonResult? Projection { get; init; }
    }
}
