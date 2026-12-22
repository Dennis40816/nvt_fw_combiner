// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace NvtFwCombiner.Infrastructure.IcFiles;

// Reports the identity of the embedded tree for the release check. It returns
// no tree content, so it selects no IC file for production.
internal static class EmbeddedIcReceiptProbe
{
    internal static bool TryHandle(string[] arguments, TextWriter output, out int exitCode)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(output);
        const string command = "--embedded-ic-receipt-probe-v1";
        exitCode = 0;
        if (!arguments.Contains(command, StringComparer.Ordinal))
        {
            return false;
        }

        if (arguments.Length != 1)
        {
            exitCode = 2;
            return true;
        }

        return Write(output, BuiltInIcTreeSource.Instance.Capture, out exitCode);
    }

    internal static bool Write(
        TextWriter output, Func<BuiltInIcTreeCaptureResult> capture, out int exitCode)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(capture);
        BuiltInIcTreeCaptureResult result = capture();
        EmbeddedIcReceiptProbeResponse response = new(
            "nfc-ic-receipt-v1", result.Capture?.ReceiptSha256, result.Capture?.FileCount,
            BuiltInIcTreeSource.LoaderSemanticVersion, result.Refusal?.Code.ToString());
        output.WriteLine(JsonSerializer.Serialize(response,
            EmbeddedIcReceiptProbeJson.Default.EmbeddedIcReceiptProbeResponse));
        exitCode = result.Capture is not null && result.Refusal is null ? 0 : 1;
        return true;
    }
}

internal sealed record EmbeddedIcReceiptProbeResponse(
    string SchemaVersion, string? ReceiptSha256, int? FileCount, string LoaderSemanticVersion, string? RefusalCode);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(EmbeddedIcReceiptProbeResponse))]
internal sealed partial class EmbeddedIcReceiptProbeJson : JsonSerializerContext;
