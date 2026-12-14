// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Domain.Firmware.Integrity;

/// <summary>Immutable run-local selection; the IC compiler admits it against the declared route and method table.</summary>
public sealed record VendorFooterIntent(string VendorId, string CapabilityId, string Algorithm);
