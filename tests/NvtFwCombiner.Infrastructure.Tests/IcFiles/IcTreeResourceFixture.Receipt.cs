// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text;
using System.Text.Json.Nodes;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

internal sealed partial class IcTreeResourceFixture
{
    internal void EditReceipt(Action<JsonObject> edit)
    {
        JsonObject receipt = Assert.IsType<JsonObject>(JsonNode.Parse(Resources[BuiltInIcTreeSource.ReceiptName]));
        edit(receipt);
        Resources[BuiltInIcTreeSource.ReceiptName] = Encoding.UTF8.GetBytes(receipt.ToJsonString());
    }
}
