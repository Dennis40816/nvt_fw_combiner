// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>One captured CtrlRAM Base and the declared footer recognized at its end, if any.</summary>
public sealed record CapturedBase(
    ReadOnlyMemory<byte> CompleteBytes,
    (ByteRange PayloadRange, VendorFooterIntent Intent)? Footer,
    CompositionIssue? Issue)
{
    /// <summary>The firmware bytes: the whole file unless a recognized footer follows them.</summary>
    public ReadOnlyMemory<byte> Payload => Footer is { } footer
        ? CompleteBytes[..checked((int)footer.PayloadRange.Length)] : CompleteBytes;

    /// <summary>Applies one footer recognition. A refused footer leaves the whole file as payload.</summary>
    public static CapturedBase From(ReadOnlyMemory<byte> completeBytes,
        (VendorFooterReadResult Read, VendorFooterIntent? Intent) recognition)
    {
        (VendorFooterReadResult read, VendorFooterIntent? intent) = recognition;
        return new(completeBytes,
            read.Issue is null && intent is not null && read.PayloadRange is { } range ? (range, intent) : null,
            read.Issue);
    }
}
