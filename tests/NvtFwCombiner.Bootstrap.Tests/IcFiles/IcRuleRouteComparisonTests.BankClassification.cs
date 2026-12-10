// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains the shared plausibility checks when a bank uses a smaller Standard template.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Exercises the AB classification owner with canonical bank extents.</summary>
    public sealed partial class Group07
    {
        /// <summary>Bank capacity, DP plausibility and TP plausibility remain independent requirements.</summary>
        [Theory]
        [InlineData("none", 0x80000, CompiledFirmwareArtifactKind.FlashCode)]
        [InlineData("dp", 0x80000, CompiledFirmwareArtifactKind.TpFirmware)]
        [InlineData("tp", 0x80000, CompiledFirmwareArtifactKind.Unknown)]
        [InlineData("none", 0x40000, CompiledFirmwareArtifactKind.Unknown)]
        public async Task AbCtrlRamBankClassificationRetainsCapacityAndPlausibility(
            string mutation, long bankCapacity, CompiledFirmwareArtifactKind kind)
        {
            ArgumentNullException.ThrowIfNull(mutation);
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(true);
            Assert.True(host.Compiler.TryCompileStandardMerge("NT51950", 0x80000,
                out CompiledComposition? compiled, out IReadOnlyList<CompositionIssue> issues),
                string.Join("; ", issues));
            byte[] candidate = CtrlRamHostInputs("nt51951-fw200-cascade2-auto-prj-599-20260731", 0x80000)[CompositionSlotIds.ReplaceBase];
            if (mutation != "none")
            {
                candidate.AsSpan(mutation == "dp" ? 0 : 0xA000, mutation == "dp" ? 0xA000 : 0x2D000).Fill(0xFF);
            }

            CompiledFirmwareArtifactClassification actual = CompiledFirmwareArtifactClassifier.Classify(
                Assert.IsType<CompiledComposition>(compiled), candidate, bankCapacity);

            Assert.Equal(kind, actual.Kind);
            Assert.Equal(5, actual.Signals.Count);
            Assert.Equal(bankCapacity, Assert.Single(actual.Signals, static signal =>
                signal.Kind == CompiledFirmwareArtifactSignalKind.DeclaredContainerCapacity).RequiredEndExclusive);
        }
    }
}
