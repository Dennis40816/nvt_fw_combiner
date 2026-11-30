// Copyright (c) 2026. All rights reserved.

using System.Globalization;

namespace NvtFwCombiner.Application.Composition;

internal static class CompositionRunIdentity
{
    internal static string Create(string prefix, bool build, DateTimeOffset utcNow, Guid nonce)
    {
        string suffix = nonce.ToString("N", CultureInfo.InvariantCulture);
        string action = build ? "build" : "preview";
        string timestamp = utcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        return $"{prefix}-{action}-{timestamp}-{suffix}";
    }
}
