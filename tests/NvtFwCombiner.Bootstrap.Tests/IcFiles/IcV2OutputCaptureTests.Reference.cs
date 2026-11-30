// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Keeps the legacy intermediate builder solely in the temporary V2 capture owner.</summary>
internal sealed partial class IcV2OutputCaptureTests
{
    /// <inheritdoc/>
    private protected override async Task<byte[]> BuildReferenceAsync(IcRuleInventoryRoute route, JsonElement recipe,
        Dictionary<string, string> paths, JsonElement baseBuild)
    {
        _ = recipe;
        _ = baseBuild;
        CompiledAuthoringSessionPreparation prepared = BootstrapTestHost.Services.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), route.IcId,
            [.. paths.Select(static pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Value, ReadFile(pair.Value)))]);
        RequireNoIssues(prepared.Issues, NotRunReason.HostPreparationFailed);
        ActiveSessionSnapshot snapshot = prepared.Snapshot ?? throw new InvalidDataException("No accepted V2 base-build session.");
        CompiledComposition composition = snapshot.ExactCapability?.CompiledComposition ??
            throw new InvalidDataException("No accepted V2 base-build capability.");
        string routeId = snapshot.ExactCapability?.Identity.RouteId ?? throw new InvalidDataException("No V2 base-build route identity.");
        IcRuleInventoryRoute inventory = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), candidate => candidate.RouteId == routeId);
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal);
        Dictionary<string, string> acceptedPaths = new(StringComparer.Ordinal);
        foreach (CompiledInputSpaceBinding binding in composition.V2Details.InputContract.SpaceBindings)
        {
            string path = paths[binding.SlotId];
            bytes.Add(binding.AddressSpaceId, ReadFile(path));
            acceptedPaths.Add(binding.AddressSpaceId, path);
        }
        PreparedProduct product = new(composition, bytes, acceptedPaths, snapshot, null, null, null);
        _baseBuilds.Add(route.RouteId, JsonSerializer.SerializeToElement(new
        {
            inventory.RouteId,
            Expected = IcFrozenV2Oracle.Product(composition),
            Selections = CapturePreparedSelections(inventory, product),
            InputBindings = composition.V2Details.InputContract.SpaceBindings.Select(binding => new
            {
                binding.AddressSpaceId,
                binding.SlotId,
                Length = bytes[binding.AddressSpaceId].LongLength,
                Sha256 = IcFrozenV2Oracle.HashBytes(bytes[binding.AddressSpaceId]),
            }).ToArray(),
        }));
        CompositionRunResult result = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            route.IcId, paths, false, TestContext.Current.CancellationToken);
        RequireRunSucceeded(result);
        return result.OutputBytes.ToArray();
    }
}
