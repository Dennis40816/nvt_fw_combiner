// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Metadata;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>One inspection-owned TP SVN observation; an optional region is the unchanged CtrlRAM BankId.</summary>
/// <param name="RegionId">When present, the observation's range is bank-local. The UI must not use it to mark or find a place in the output layout.</param>
/// <param name="Observation">The same decoded instance forwarded to the firmware display.</param>
public sealed record AuthoringTpSvnObservation(string? RegionId, TpSvnObservation Observation);
