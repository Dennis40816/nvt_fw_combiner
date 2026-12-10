// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the selected inspection source in a fresh host with an unloadable V2 registry.</summary>
public sealed class IcBaseInspectionSourceIsolationTests
{
    /// <summary>Every Base end-flag query succeeds independently of the removed V2 trust index.</summary>
    [Fact]
    public async Task BaseEndFlagInspectionSurvivesUnavailableV2Registry()
    {
        using CatalogProbeCopy copy = new();
        File.Delete(copy.IndexPath);

        JsonNode result = await copy.RunAsync("ic-base-inspection");

        Assert.True(result["v2Refused"]!.GetValue<bool>());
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
