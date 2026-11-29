// Copyright (c) 2026 MSP/FW3. All rights reserved.

namespace NvtFwCombiner.Profiles.IcReload;

// Identifies the immutable baseline only. It confers no support or Golden status.
internal sealed record IcTreeSourceIdentity(string TreeDigest, int FileCount, int SchemaVersion);
