// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Provides the explicitly compiled, local-only V2 capture tool.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    /// <summary>Captures current V2 values only after explicit host opt-in; CI cannot compile this tool.</summary>
    [Fact]
    [Trait("Category", "FrozenOracleGeneration")]
    public async Task GenerateFrozenOracleAsync()
    {
        await GenerateFrozenOracleCoreAsync();
    }

    private async Task GenerateFrozenOracleCoreAsync()
    {
        IcFrozenOracle.Require(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")), "Frozen generation is forbidden in CI.");
#if NFC_FROZEN_ORACLE_OVERWRITE
        const bool overwrite = true;
#else
        const bool overwrite = false;
#endif
        ImmutableArray<IcRuleInventoryRoute> inventory = IcRuleRouteComparisonFixture.LoadRoutes();
        string[] groups = [.. inventory.Select(static route => route.IcId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        RequireWritableFrozenFiles(groups, overwrite);
        using IcRuleRouteComparisonTests comparisons = new(output, products);
        ImmutableDictionary<string, ImmutableArray<IcFrozenSelection>> selections = comparisons.CaptureFrozenSelections(useIcFiles: false);
        ImmutableDictionary<string, IcFrozenOutput> outputs = await CaptureFrozenOutputsAsync(useIcFiles: false);
        ImmutableArray<IcFrozenGroup> captured = [.. groups.Select(group => new IcFrozenGroup(IcFrozenOracle.SchemaName, 1, group,
            [.. inventory.Where(route => route.IcId == group).OrderBy(static route => route.RouteId, StringComparer.Ordinal)
                .Select(route => new IcFrozenRoute(route.RouteId, selections[route.RouteId], outputs[route.RouteId]))]))];
        IcFrozenOracle.ValidateInventory(captured, inventory);
        // Finish every fallible compilation/execution before opening any baseline file.
        Dictionary<string, byte[]> documents = captured.ToDictionary(static group => group.Group,
            EncodeFrozenGroup, StringComparer.Ordinal);
        foreach (string group in groups)
        {
            using FileStream stream = new(FrozenFile(group), overwrite ? FileMode.Create : FileMode.CreateNew, FileAccess.Write);
            stream.Write(documents[group]);
        }
        output.WriteLine("Captured 94 routes and 99 selections from V2. Review the generated diff before integration.");
    }

    private static void RequireWritableFrozenFiles(string[] groups, bool overwrite)
    {
        IcFrozenOracle.Require(Directory.Exists(IcFrozenOracle.DirectoryPath), "Frozen destination is missing.");
        IcFrozenOracle.Require(File.Exists(Path.Combine(IcFrozenOracle.DirectoryPath, IcFrozenOracle.SchemaName)), "Frozen schema is missing.");
        foreach (string group in groups)
        {
            if (!overwrite && File.Exists(FrozenFile(group)))
            {
                throw new IOException("Frozen data already exists; pass -p:NfcFrozenOracleOverwrite=true explicitly.");
            }
        }
    }

    private static string FrozenFile(string group)
    {
        return RepositoryPaths.PathFromRelative(IcFrozenOracle.DirectoryPath, group + ".json");
    }

    private static byte[] EncodeFrozenGroup(IcFrozenGroup group)
    {
        string rows = string.Join(",\n", group.Routes.Select(static route => "    " + IcFrozenOracle.Canonical(route)));
        string text = "{\n  \"$schema\": \"" + IcFrozenOracle.SchemaName + "\",\n  \"schemaVersion\": 1,\n  \"group\": \"" +
            group.Group + "\",\n  \"routes\": [\n" + rows + "\n  ]\n}\n";
        IcFrozenOracle.Require(text.Count(static character => character == '\n') <= 400, "Frozen group exceeds 400 lines.");
        return new UTF8Encoding(false).GetBytes(text);
    }
}
