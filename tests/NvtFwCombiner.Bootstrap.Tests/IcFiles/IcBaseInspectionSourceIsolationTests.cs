// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the selected IC inspection source in a fresh executable host.</summary>
public sealed class IcBaseInspectionSourceIsolationTests
{
    /// <summary>Every Base end-flag query retains its exact declared resolution in a fresh host.</summary>
    [Fact]
    public async Task BaseEndFlagInspectionRetainsAllDeclaredResolutionsInFreshHost()
    {
        using CatalogProbeCopy copy = new();
        JsonNode result = await copy.RunAsync("ic-base-inspection");

        JsonObject expected = JsonNode.Parse("""
            {
              "NT51917": {"succeeded":true,"legacy":false,"space":"flash","start":217084,"length":4},
              "NT51919": {"succeeded":true,"legacy":true,"space":null,"start":null,"length":null},
              "NT51923": {"succeeded":true,"legacy":false,"space":"flash","start":245756,"length":4},
              "NT51925": {"succeeded":true,"legacy":false,"space":"flash","start":196604,"length":4},
              "NT51926": {"succeeded":true,"legacy":false,"space":"flash","start":245756,"length":4},
              "NT51927": {"succeeded":true,"legacy":false,"space":"flash","start":217084,"length":4},
              "NT51928": {"succeeded":true,"legacy":false,"space":"flash","start":217084,"length":4},
              "NT51929": {"succeeded":true,"legacy":true,"space":null,"start":null,"length":null},
              "NT51932": {"succeeded":true,"legacy":true,"space":null,"start":null,"length":null},
              "NT51950": {"succeeded":true,"legacy":false,"space":"flash","start":225276,"length":4},
              "NT51951": {"succeeded":true,"legacy":false,"space":"flash","start":225276,"length":4},
              "NT00000": {"succeeded":false,"legacy":false,"space":null,"start":null,"length":null}
            }
            """)!.AsObject();
        Assert.True(JsonNode.DeepEquals(expected, result["resolutions"]), result.ToJsonString());
    }
}
