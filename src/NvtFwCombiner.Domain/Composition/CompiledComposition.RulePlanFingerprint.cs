// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;
using System.Text;
using static NvtFwCombiner.Domain.Firmware.FirmwareFingerprintWriter;

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompiledComposition
{
    /// <summary>Returns the plan-only identity of every executable plan fact. It is never support admission.</summary>
    // Reuse the canonical serializers. Authoring ids, reasons and provenance
    // do not change execution; order and every executable processor fact do.
    public static string FingerprintRulePlan(CompositionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        StringBuilder builder = new("nfc.rule-plan.v1\n");
        AppendField(builder, "plan.output-space", plan.OutputSpaceId);
        ImageInitialization[] initializations = [.. plan.Initializations.OrderBy(static item => item.TargetSpaceId, StringComparer.Ordinal)];
        AddressSpace[] spaces = [.. plan.AddressSpaces.OrderBy(static item => item.AddressSpaceId, StringComparer.Ordinal)];
        AppendList(builder, "plan.initializer", initializations, AppendInitialization);
        AppendList(builder, "plan.address-space", spaces, AppendAddressSpace);
        for (int index = 0; index < plan.OrderedOperations.Count; index++)
        {
            CompositionOperation operation = plan.OrderedOperations[index];
            string prefix = FormattableString.Invariant($"plan.operation[{index}]");
            AppendOperationExecutionSemantics(builder, operation, prefix, includeIdentity: false);
            AppendProcessor(builder, prefix, operation.ExternalProcessorInvocation);
        }
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }
}
