// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Numerics;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private static ScalarTransform LowerScalarTransform(IcRuleSelection selection, IcStep step,
        ScalarTransformWidth width, ScalarTransformByteOrder order)
    {
        ScalarTransformAddendSource source = step.AddendSource ??
            (selection.Plan.RequireAddendSource
                ? throw BankError(selection, IcFileErrorCode.MissingFact, "transform.addend-source")
                : ScalarTransformAddendSource.Fixed);
        long addend = step.Addend ?? throw BankError(selection, IcFileErrorCode.MissingFact, "transform.addend");
        return source.Kind == ScalarTransformAddendSourceKind.RegionInstanceDelta
            ? BankDeltaTransform(selection, width, order, source, addend)
            : new ScalarTransform(width, order, new BigInteger(addend), null, ScalarTransformOverflowPolicy.Reject, source);
    }

    private static ScalarTransform BankDeltaTransform(IcRuleSelection selection, ScalarTransformWidth width,
        ScalarTransformByteOrder order, ScalarTransformAddendSource source, long declaredAddend)
    {
        IcBank from = BankInstance(selection, source.SourceRegionInstanceId);
        IcBank to = BankInstance(selection, source.TargetRegionInstanceId);
        if (selection.Layout.Regions[from.Id].Space != selection.Layout.Regions[to.Id].Space)
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "transform.addend-source.address-space");
        }

        long delta = checked(to.Start - from.Start);
        return declaredAddend == delta
            ? new ScalarTransform(width, order, new BigInteger(delta), null, ScalarTransformOverflowPolicy.Reject, source)
            : throw BankError(selection, IcFileErrorCode.InvalidField, "transform.addend-source.delta");
    }

    private static IcBank BankInstance(IcRuleSelection selection, string? id)
    {
        IcBank[] banks = [.. selection.Layout.Banks.Where(bank => bank.InstanceId == id)];
        return banks is not [IcBank bank] || !selection.Layout.Regions.TryGetValue(bank.Id, out IcRegion? region)
            ? throw BankError(selection, IcFileErrorCode.MissingFact, id ?? "transform.addend-source")
            : region.Origin == "map" && region.Range.Start == bank.Start
                ? bank
                : throw BankError(selection, IcFileErrorCode.InvalidField, bank.Id);
    }
}
