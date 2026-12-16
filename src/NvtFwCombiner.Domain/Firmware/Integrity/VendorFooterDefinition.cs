// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Firmware.Integrity;

/// <summary>Canonical method and filename mark admitted for one FlashCode finishing step.</summary>
public sealed record VendorFooterDefinition(byte Code, string Algorithm, string FileNameMark);
