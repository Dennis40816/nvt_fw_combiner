using System.Collections.Immutable;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Synthetic UI publications, independent of firmware algorithms, codes and output calculation.</summary>
public static class VendorOptionsSamples
{
    /// <summary>A stable capability identifier used only by these test publications.</summary>
    public const string FooterId = "output-footer";

    /// <summary>Sample vendor groups in their declared display order.</summary>
    public static ImmutableArray<VendorChoice> Vendors { get; } =
    [
        new("inx", VendorKind.PanelMaker, "INX"),
        new("example-a", VendorKind.Tier1, "Example vendor A"),
        new("example-b", VendorKind.Oem, "Example vendor B"),
    ];

    /// <summary>Illustrative labels matching the approved UI reference; no method-code table is copied.</summary>
    public static ImmutableArray<VendorOptionChoice> Methods { get; } =
    [
        new("checksum32", "checksum32", true),
        new("crc32", "crc32", false),
    ];

    /// <summary>Creates one complete footer publication from caller-owned choices and permissions.</summary>
    public static VendorCapability Footer(IReadOnlyList<VendorOptionChoice>? choices = null,
        bool available = true, bool canChange = true)
    {
        return new VendorCapability(FooterId, VendorFooterOptionIds.TypeId, VendorFooterOptionIds.TitleKey,
            available, available ? null : new UiPortMessage("vendor-options.unavailable", []),
            [new VendorToggleSetting(VendorFooterOptionIds.Enabled, false, canChange,
                canChange ? null : new UiPortMessage("vendor-options.read-only", [])),
             new VendorChoiceSetting(VendorFooterOptionIds.Method, null, choices ?? Methods, canChange,
                canChange ? null : new UiPortMessage("vendor-options.read-only", []))]);
    }

    /// <summary>Creates a fresh fake with optional list or capability overrides.</summary>
    public static FakeVendorOptionsSession Create(IReadOnlyList<VendorChoice>? vendors = null,
        IReadOnlyList<VendorCapability>? capabilities = null)
    {
        IReadOnlyList<VendorChoice> source = vendors ?? Vendors;
        return new FakeVendorOptionsSession(source, source.ToDictionary(static vendor => vendor.Id,
            _ => capabilities ?? [Footer()], StringComparer.Ordinal));
    }
}
