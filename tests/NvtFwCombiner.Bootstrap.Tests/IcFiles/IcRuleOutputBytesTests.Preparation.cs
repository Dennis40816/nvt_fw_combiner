// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Globalization;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Prepares product compilations using the baseline recipe's host inputs.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    private sealed record PreparedProduct(CompiledComposition Composition, Dictionary<string, byte[]> Bytes,
        Dictionary<string, string> Paths, ActiveSessionSnapshot? Session, string? Number,
        TopologySelection? Topology, string? Format);

    private Task<CompositionHostServices> BaselineHostAsync()
    {
        return products.GetOrCompile("output-bytes-v2-host", "v2", async () =>
        {
            CompositionHostServices host = await CanonicalCapabilityCatalogMigrationTests.CreateV2HostAsync(
                new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools")),
                IsolatedLocalState.CreateDirectory("output-bytes-v2"), TestContext.Current.CancellationToken);
            Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
            return host;
        });
    }

    private async Task<(PreparedProduct Baseline, PreparedProduct Candidate)> PrepareProductsAsync(
        IcRuleInventoryRoute route, JsonElement recipe, PreparedInputs inputs)
    {
        CanonicalCapabilityPolicyRoute policy = Assert.Single(products.Policy.Routes, row => row.Identity.RouteId == route.RouteId);
        Assert.Equal(policy.CapabilityFingerprint, Text(recipe, "capabilityFingerprint"));
        CapabilityRouteIdentity identity = policy.Identity;
        Dictionary<string, string> paths = inputs.MirrorCase.HasValue
            ? inputs.Paths : BindPaths(route, recipe, inputs, identity.WorkflowId);
        if (identity.WorkflowId is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace)
        {
            PreparedProduct general = PrepareGeneralProduct(identity, recipe, inputs, paths);
            return (general, general);
        }
        CanonicalCapabilityPolicySnapshot baselinePolicy = products.GetOrCompile("output-bytes-v2-policy", "v2",
            CanonicalCapabilityCatalogMigrationTests.LoadV2Policy);
        CanonicalCapabilityPolicyRoute baseline = Assert.Single(baselinePolicy.Routes, row => row.Identity == identity);
        return (await PrepareSessionAsync(await BaselineHostAsync(), baseline, route, recipe, paths, inputs.MirrorCase),
            await PrepareSessionAsync(BootstrapTestHost.ProductServices, policy, route, recipe, paths, inputs.MirrorCase));
    }

    private static async Task<PreparedProduct> PrepareSessionAsync(CompositionHostServices host,
        CanonicalCapabilityPolicyRoute policy, IcRuleInventoryRoute route, JsonElement recipe, Dictionary<string, string> paths,
        JsonElement? mirrorCase = null)
    {
        CapabilityRouteIdentity identity = policy.Identity;
        ActiveSessionSnapshot? snapshot;
        IReadOnlyList<CompositionIssue> issues;
        string? number = null;
        TopologySelection? topology = null;
        string? format = null;
        if (identity.WorkflowId == ExperienceIds.CtrlRamReplace)
        {
            number = mirrorCase is { } ownerCase
                ? Text(ownerCase, "numberToken") : NumberToken(host, route.IcId, RecipeCount(route, recipe));
            CtrlRamAuthoringDraftState? draft = recipe.TryGetProperty("bank", out JsonElement bank)
                ? new AbCtrlRamDraftState(bank.GetString() switch
                {
                    "a" => AbCtrlRamBankSelection.A,
                    "b" => AbCtrlRamBankSelection.B,
                    "both" => AbCtrlRamBankSelection.Both,
                    _ => throw new InvalidDataException("Unknown recipe bank selection."),
                }) : null;
            Dictionary<string, byte[]> bytes = paths.ToDictionary(static pair => pair.Key,
                static pair => ReadFile(pair.Value), StringComparer.Ordinal);
            CtrlRamAuthoringSessionPreparation prepared = host.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), route.IcId, number, paths, bytes, draft);
            snapshot = prepared.AcceptedSession;
            issues = prepared.Issues;
        }
        else
        {
            (CompiledAuthoringSessionPreparation prepared, TopologySelection? selectedTopology, string? selectedFormat) =
                await PrepareMergeSessionAsync(host, route, identity, recipe, paths);
            topology = selectedTopology;
            format = selectedFormat;
            snapshot = prepared.Snapshot;
            issues = prepared.Issues;
        }
        RequireNoIssues(issues, NotRunReason.HostPreparationFailed);
        if (snapshot?.ExactCapability is not { } capability)
        {
            throw new OutputBytesUnavailableException(NotRunReason.HostPreparationFailed, "No accepted exact product capability.");
        }
        Assert.Equal(route.RouteId, capability.Identity.RouteId);
        Assert.Equal(policy.CapabilityFingerprint, capability.CapabilityFingerprint);
        CompiledComposition composition = capability.CompiledComposition;
        Dictionary<string, byte[]> acceptedBytes = new(StringComparer.Ordinal);
        Dictionary<string, string> acceptedPaths = new(StringComparer.Ordinal);
        foreach (CompiledInputSpaceBinding binding in composition.V2Details.InputContract.SpaceBindings)
        {
            if (CompositionRunService.IsPrivateBankReference(composition, binding.AddressSpaceId))
            {
                continue;
            }
            string key = binding.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase ? CompositionSlotIds.ReplaceBase : binding.AddressSpaceId;
            string path = paths[key];
            acceptedBytes.Add(binding.AddressSpaceId, ReadFile(path));
            acceptedPaths.Add(binding.AddressSpaceId, path);
        }
        return new PreparedProduct(composition, acceptedBytes, acceptedPaths, snapshot, number, topology, format);
    }

    private static async Task<(CompiledAuthoringSessionPreparation Preparation, TopologySelection? Topology, string? Format)>
        PrepareMergeSessionAsync(CompositionHostServices host, IcRuleInventoryRoute route, CapabilityRouteIdentity identity,
            JsonElement recipe, Dictionary<string, string> paths)
    {
        if (identity.WorkflowId == ExperienceIds.StandardMerge)
        {
            return (host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), route.IcId,
                [.. paths.Select(static pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Value, ReadFile(pair.Value)))]), null, null);
        }
        if (identity.WorkflowId != ExperienceIds.AbMerge)
        {
            throw new OutputBytesUnavailableException(NotRunReason.UnsupportedRecipe, identity.WorkflowId);
        }
        string? token = recipe.TryGetProperty("topology", out JsonElement declaredTopology) ? declaredTopology.GetString()
            : identity.IcCountVariant == "1-ic" ? "single" : identity.IcCountVariant == "2-plus-ic" ? "cascade" : null;
        // The baseline explicitly requests single topology, including topology-unscoped native cases.
        // Their metadata does not have to report an IC Count (the certified AB runner uses the same request).
        TopologySelection? topology = token is null ? null : new TopologySelection(token == "single" ? 1 : RecipeCount(route, recipe),
            token, TopologySelectionSource.Requested, "baseline-recipe");
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(host,
            route.IcId, paths, TestContext.Current.CancellationToken, topology);
        string? format = null;
        if (prepared.Snapshot is { } accepted)
        {
            (AbMergeFormatSelection? selection, IReadOnlyList<CompositionIssue> issues) =
                await ((AbMergeAuthoringExperience)host.AbMergeAuthoring).AssessAcceptedFormatAsync(accepted, TestContext.Current.CancellationToken);
            RequireNoIssues(issues, NotRunReason.HostPreparationFailed);
            format = selection?.FormatId;
        }
        return (prepared, topology, format);
    }

    private PreparedProduct PrepareGeneralProduct(CapabilityRouteIdentity identity, JsonElement recipe,
        PreparedInputs inputs, Dictionary<string, string> paths)
    {
        bool merge = identity.WorkflowId == ExperienceIds.GeneralMerge;
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal);
        Dictionary<string, string> boundPaths = new(StringComparer.Ordinal);
        List<ExplicitMapping> mappings = [];
        int sequence = 0;
        foreach (JsonElement binding in recipe.GetProperty("bindings").EnumerateArray().Where(static row => Text(row, "option") == "--mapping"))
        {
            sequence++;
            string source = $"source-{sequence}";
            string name = Text(binding, "input");
            long sourceStart = binding.TryGetProperty("sourceStart", out JsonElement start) ? start.GetInt64() : 0;
            long length = binding.GetProperty("length").GetInt64();
            mappings.Add(new ExplicitMapping($"baseline-mapping-{sequence}", sequence,
                merge ? ExplicitMappingOperationKind.CopyRange : ExplicitMappingOperationKind.ReplaceRange,
                source, new ByteRange(sourceStart, length), CompositionAddressSpaceIds.OutputImage,
                new ByteRange(binding.GetProperty("targetStart").GetInt64(), length), OverlapPolicy.Reject, 1, "Baseline recipe mapping"));
            bytes.Add(source, inputs.Bytes[name]);
            boundPaths.Add(source, inputs.Paths[name]);
        }
        V2CompositionPlanCompileResult result;
        if (merge)
        {
            GeneralMergeV2CandidateRegistration registration = BuiltInV2RegistrationRegistry.GeneralMergeByIc[identity.IcId];
            V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(recipe.GetProperty("size").GetInt64(),
                recipe.GetProperty("fill").GetByte()),
                [.. bytes.Select(static pair => new V2ExplicitMappingInputBinding(pair.Key, "source", pair.Value.LongLength))], mappings);
            result = products.GetOrCompile("output-bytes-general", new { identity.IcId, Recipe = recipe.GetRawText() },
                () => registration.Bundle.CompileLogicalOutput(registration.ProfileId, registration.ProfileVersion, identity.IcId, request));
        }
        else
        {
            byte[] reference = ReadFile(paths[CompositionSlotIds.ReplaceBase]);
            bytes.Add(GeneralReplaceV2Registration.ReferenceAddressSpaceId, reference);
            boundPaths.Add(GeneralReplaceV2Registration.ReferenceAddressSpaceId, paths[CompositionSlotIds.ReplaceBase]);
            result = products.GetOrCompile("output-bytes-general", new { identity.IcId, Recipe = recipe.GetRawText() },
                () => BuiltInV2RegistrationRegistry.GeneralReplaceByIc[identity.IcId].Compile(reference.LongLength,
                    [.. bytes.Where(static pair => pair.Key != GeneralReplaceV2Registration.ReferenceAddressSpaceId)
                        .Select(static pair => new AddressSpace(pair.Key, pair.Value.LongLength, AddressSpaceMutability.Immutable))], mappings));
        }
        RequireNoIssues(result.Issues, NotRunReason.HostPreparationFailed);
        CompiledComposition composition = result.CompiledComposition ??
            throw new OutputBytesUnavailableException(NotRunReason.HostPreparationFailed, "General compiler returned no composition.");
        return new PreparedProduct(composition, bytes, boundPaths, null, merge ? null : Text(recipe, "icNumber"), null, null);
    }

    private static Dictionary<string, string> BindPaths(
        IcRuleInventoryRoute route, JsonElement recipe, PreparedInputs inputs, string workflow)
    {
        if (Text(recipe, "kind") == "native" && !recipe.TryGetProperty("bindings", out _))
        {
            if (workflow == ExperienceIds.CtrlRamReplace)
            {
                Dictionary<string, string> replacements = inputs.Paths.Where(static pair =>
                    pair.Key.StartsWith("replace-ctrlram-", StringComparison.Ordinal))
                    .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
                JsonElement execution = NativeExecutionRecipe(route, recipe);
                string reference = inputs.Paths.ContainsKey("reference-base") ? "reference-base"
                    : execution.ValueKind == JsonValueKind.Object && execution.TryGetProperty("tpBaseArtifactId", out JsonElement tpBase)
                        ? tpBase.GetString() ?? string.Empty : "tp-input";
                replacements.Add(CompositionSlotIds.ReplaceBase, inputs.Paths[reference]);
                return replacements;
            }
            return inputs.Paths.Where(static pair => pair.Key is "dp-input" or "tp-input" or "ldc-input" or
                "dp-ab-input" or "tp-a-input" or "tp-b-input")
                .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        }
        Dictionary<string, string> paths = new(StringComparer.Ordinal);
        foreach (JsonElement binding in recipe.GetProperty("bindings").EnumerateArray())
        {
            string option = Text(binding, "option");
            if (option == "--mapping")
            {
                continue;
            }
            string slot = option switch
            {
                "--dp" => "dp-input",
                "--tp" => "tp-input",
                "--ldc" => "ldc-input",
                "--dp-ab" => "dp-ab-input",
                "--tp-a" => "tp-a-input",
                "--tp-b" => "tp-b-input",
                "--base" => CompositionSlotIds.ReplaceBase,
                "--ctrlram" => Text(binding, "slotId"),
                _ => throw new InvalidDataException($"Unknown recipe option: {option}"),
            };
            string name = binding.TryGetProperty("input", out JsonElement generated) ? generated.GetString() ?? string.Empty
                : option == "--ctrlram" ? Text(binding, "slotId") : Text(binding, "artifactId");
            paths.Add(slot, inputs.Paths[name]);
        }
        return paths;
    }

    private static int RecipeCount(IcRuleInventoryRoute route, JsonElement recipe)
    {
        if (recipe.TryGetProperty("icCount", out JsonElement count))
        {
            return count.GetInt32();
        }
        JsonElement manifest = ReadCanonicalManifest();
        string caseId = recipe.TryGetProperty("caseId", out JsonElement declared) ? declared.GetString() ?? string.Empty
            : Text(Assert.Single(manifest.GetProperty("routeEvidence").EnumerateArray(),
                row => Text(row, "routeId") == route.RouteId), "caseId");
        HashSet<string> visited = new(StringComparer.Ordinal);
        while (visited.Add(caseId))
        {
            JsonElement entry = Assert.Single(manifest.GetProperty("cases").EnumerateArray(), row => Text(row, "caseId") == caseId);
            string path = RepositoryPaths.PathFromRelative(CanonicalGoldenTestData.Root, Text(entry, "manifestPath"));
            using FileStream stream = File.OpenRead(path);
            using JsonDocument document = JsonDocument.Parse(stream);
            JsonElement metadata = document.RootElement;
            if (metadata.TryGetProperty("icCount", out JsonElement caseCount))
            {
                return caseCount.GetInt32();
            }
            caseId = Text(metadata.GetProperty("alias"), "sourceCaseId");
        }
        throw new InvalidDataException("Canonical case alias cycle.");
    }

    private static string NumberToken(CompositionHostServices host, string icId, int count)
    {
        string[] choices = [.. host.Catalog.GetCurrentSnapshot().SelectorPublication
            .GetNumberSelectionChoices(icId, ExperienceIds.CtrlRamReplace).Select(static choice => choice.Token).Distinct(StringComparer.Ordinal)];
        string numeric = count.ToString(CultureInfo.InvariantCulture);
        if (choices.Contains(numeric, StringComparer.Ordinal))
        {
            return numeric;
        }
        string[] matching = [.. choices.Where(token => count == 1 ? token == "single" : token != "single")];
        return matching is [string token] ? token : throw new OutputBytesUnavailableException(
            NotRunReason.HostPreparationFailed, "Recipe IC Count has no unique published selection token.");
    }

    private static void RequireNoIssues(IEnumerable<CompositionIssue> issues, NotRunReason reason)
    {
        CompositionIssue[] errors = [.. issues.Where(static issue => issue.Severity == CompositionIssueSeverity.Error)];
        if (errors.Length != 0)
        {
            throw new OutputBytesUnavailableException(reason, string.Join("; ", errors.Select(static issue => issue.Code + ": " + issue.Message)));
        }
    }

    private static void RequireRunSucceeded(CompositionRunResult result)
    {
        RequireNoIssues(result.Report.Issues, NotRunReason.ExecutionFailed);
        if (!result.Succeeded)
        {
            throw new OutputBytesUnavailableException(NotRunReason.ExecutionFailed, "Product execution did not succeed.");
        }
    }
}
