// Copyright (c) 2026 MSP/FW3. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Declared INX choices and delivery rules for each FlashCode.</summary>
public sealed record InxFooterPolicy(
    bool PromptEachOutput,
    bool RememberChoice,
    bool PerFlashCode,
    string FilenameMark,
    bool ExplicitCliOption);
