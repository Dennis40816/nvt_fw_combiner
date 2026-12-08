// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

public sealed partial class IcVendorOptionsDeclarationTests
{
    /// <summary>Every declared route participates without inferring capability from its IC name.</summary>
    public static TheoryData<string> FooterRoutes => [.. LoadFooterCatalog().VendorCapabilities[0].RouteIds];

    /// <summary>Each declared Standard route retains its complete off plan and appends one final bounded operation.</summary>
    [Theory]
    [MemberData(nameof(FooterRoutes))]
    public void DeclaredRoutesCompileOneFinalFooter(string routeId)
    {
        ArgumentNullException.ThrowIfNull(routeId);
        IcRuleCatalog catalog = LoadFooterCatalog();
        (IcRuleSelection selection, IcRuleCompileRequest request) = FooterRequest(catalog, routeId);
        IcCompiledRulePlan baseline = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        IcCompiledRulePlan enabled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection,
            request with { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32") }));

        long length = baseline.Plan.OutputInitialization.Capacity;
        Assert.Equal(length + 16, enabled.Plan.OutputInitialization.Capacity);
        CompositionOperation footer = enabled.Plan.OrderedOperations[^1];
        Assert.Equal(CompositionOperationKind.AppendVendorFooter, footer.Kind);
        Assert.Equal(CompositionAddressSpaceIds.OutputImage, footer.SourceSpaceId);
        Assert.Equal(CompositionAddressSpaceIds.OutputImage, footer.TargetSpaceId);
        Assert.Equal(new ByteRange(0, length), footer.SourceRange);
        Assert.Equal(new ByteRange(length, 16), Assert.Single(footer.DeclaredWriteRanges));
        CompositionPlan prefix = new(baseline.Plan.Initializations, baseline.Plan.OutputSpaceId,
            baseline.Plan.AddressSpaces, enabled.Plan.OrderedOperations.SkipLast(1));
        Assert.Equal(CompiledComposition.FingerprintRulePlan(baseline.Plan), CompiledComposition.FingerprintRulePlan(prefix));
        Assert.Equal(CompiledComposition.FingerprintRulePlan(baseline.Plan),
            CompiledComposition.FingerprintRulePlan(IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request)).Plan));
        CompositionExecutionInput input = new(baseline.Plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .ToDictionary(static space => space.AddressSpaceId,
                static space => Enumerable.Repeat((byte)0xFF, checked((int)space.Length)).ToArray(), StringComparer.Ordinal),
            new DateTimeOffset(2026, 12, 6, 23, 59, 59, TimeSpan.FromHours(8)));
        CompositionExecutionResult originalBytes = CompositionEngine.Execute(baseline.Plan, input);
        CompositionExecutionResult appendedBytes = CompositionEngine.Execute(enabled.Plan, input);
        Assert.Equal(CompositionExecutionStatus.Succeeded, originalBytes.Status);
        Assert.Equal(CompositionExecutionStatus.Succeeded, appendedBytes.Status);
        Assert.Equal(length + 16, appendedBytes.OutputBytes.Length);
        Assert.Equal(originalBytes.OutputBytes.ToArray(), appendedBytes.OutputBytes[..checked((int)length)].ToArray());
    }

    /// <summary>The compiler uses each method's declared code and algorithm from the one loaded method table.</summary>
    [Theory]
    [InlineData("checksum32", (byte)0)]
    [InlineData("crc32", (byte)1)]
    [InlineData("md5", (byte)2)]
    [InlineData("sha1", (byte)3)]
    [InlineData("sha256", (byte)4)]
    public void DeclaredMethodsLowerTheirExactMetadata(string algorithm, byte code)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        IcRuleCatalog catalog = LoadFooterCatalog();
        (IcRuleSelection selection, IcRuleCompileRequest request) = FooterRequest(catalog, catalog.VendorCapabilities[0].RouteIds[0]);

        IcCompiledRulePlan enabled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection,
            request with { FooterIntent = new VendorFooterIntent("inx", "inx-footer", algorithm) }));

        Assert.Equal((code, algorithm), enabled.Plan.OrderedOperations[^1].VendorFooterMethod);
    }

    /// <summary>Unknown vendors, capabilities, methods and route identities cannot enable a declared primitive.</summary>
    [Theory]
    [InlineData("other", "inx-footer", "checksum32", "profile.ic.vendor-footer.route-not-declared")]
    [InlineData("inx", "other", "checksum32", "profile.ic.vendor-footer.route-not-declared")]
    [InlineData("inx", "inx-footer", "unknown", "profile.ic.vendor-footer.method-not-declared")]
    public void ForeignIntentIsRefused(string vendor, string capability, string algorithm, string expected)
    {
        ArgumentNullException.ThrowIfNull(vendor);
        ArgumentNullException.ThrowIfNull(capability);
        ArgumentNullException.ThrowIfNull(algorithm);
        IcRuleCatalog catalog = LoadFooterCatalog();
        (IcRuleSelection selection, IcRuleCompileRequest request) = FooterRequest(catalog, catalog.VendorCapabilities[0].RouteIds[0]);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            request with { FooterIntent = new VendorFooterIntent(vendor, capability, algorithm) }), IcFileErrorCode.InvalidCompilation);

        Assert.Equal(expected, error.Subject);
    }

    /// <summary>A removed route declaration refuses even when its plan still has a footer invocation.</summary>
    [Fact]
    public void UndeclaredRouteRefusesWithoutChangingOffPlan()
    {
        IcRuleCatalog catalog = LoadFooterCatalog();
        (IcRuleSelection selection, IcRuleCompileRequest request) = FooterRequest(catalog, catalog.VendorCapabilities[0].RouteIds[0]);
        IcCompiledRulePlan baseline = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));
        catalog = catalog with { VendorCapabilities = [] };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            request with { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32") }), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.ic.vendor-footer.route-not-declared", error.Subject);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(baseline.Plan), CompiledComposition.FingerprintRulePlan(
            IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request)).Plan));
    }

    /// <summary>AB remains a typed refusal even though the shared tool name contains AB.</summary>
    [Fact]
    public void AbRouteRefusesFooter()
    {
        IcRuleCatalog catalog = LoadFooterCatalog();
        IcPublishedRoute route = catalog.PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == ExperienceIds.AbMerge);
        (IcRuleSelection selection, IcRuleCompileRequest request) = FooterRequest(catalog, route.RouteId);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            request with { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32") }), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.ic.vendor-footer.route-not-declared", error.Subject);
    }

    /// <summary>The old scalar switch alone cannot authorize a vendor operation.</summary>
    [Fact]
    public void ScalarSwitchWithoutTypedIntentRefuses()
    {
        IcRuleCatalog catalog = LoadFooterCatalog();
        (IcRuleSelection selection, IcRuleCompileRequest request) = FooterRequest(catalog, catalog.VendorCapabilities[0].RouteIds[0]);
        selection = selection with { Facts = selection.Facts.SetItem("setting.vendor-footer", IcFactValue.Boolean(true)) };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.ic.vendor-footer.intent-required", error.Subject);
    }

    /// <summary>Checked growth refuses arithmetic overflow without constructing an executable artifact.</summary>
    [Fact]
    public void FooterOutputOverflowRefuses()
    {
        IcRuleCatalog catalog = LoadFooterCatalog();
        (IcRuleSelection selection, IcRuleCompileRequest request) = FooterRequest(catalog, catalog.VendorCapabilities[0].RouteIds[0]);
        selection = selection with
        {
            Layout = selection.Layout with { SourceEnvelope = null },
            Plan = selection.Plan with { Initial = selection.Plan.Initial with { Length = new IcExtent(long.MaxValue, null, null) } },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            request with { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32") }), IcFileErrorCode.RangeOverflow);
    }

    /// <summary>A 128 KiB DP capture cannot borrow the footer's bytes to satisfy required source views.</summary>
    [Fact]
    public void ShortDpCannotBorrowFooterCoverage()
    {
        IcRuleCatalog catalog = LoadFooterCatalog();
        string routeId = catalog.VendorCapabilities[0].RouteIds.First(static id => id.EndsWith("nt51951-standard-merge-256k", StringComparison.Ordinal));
        (IcRuleSelection selection, IcRuleCompileRequest request) = FooterRequest(catalog, routeId);
        request = request with
        {
            Inputs = [.. request.Inputs.Select(static input => input.SlotId == "dp-input" ? input with { Length = 0x20000 } : input)],
            FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32"),
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.v2.plan.invalid-view", error.Subject);
    }

    private static IcRuleCatalog LoadFooterCatalog()
    {
        return IcFileAssertions.Success(IcFileTreeLoader.Load(Snapshot()));
    }

    private static (IcRuleSelection Selection, IcRuleCompileRequest Request) FooterRequest(IcRuleCatalog catalog, string routeId)
    {
        IcPublishedRoute route = catalog.PublishedRoutes.First(route => route.RouteId == routeId);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        IcRuleSelection selection = IcFileAssertions.Success(IcRuleSelector.Select(catalog, route.Publication.Axes.IcId,
            declaration.BindingId, declaration.Facts));
        IcRuleCompileRequest request = new([.. selection.Plan.UsesInputs.Where(slot => selection.Layout.Inputs[slot].Required ||
            selection.Facts.ContainsKey(slot)).Select(slot => new IcResolvedInput(
                selection.Contract!.Bindings.First(binding => binding.SourceInput == slot).Definition.AddressSpaceId,
                slot, IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(selection.Layout.Inputs[slot], selection.Plan.Mark).Length))], [], [])
        {
            RouteId = routeId,
        };
        return (selection, request);
    }
}
