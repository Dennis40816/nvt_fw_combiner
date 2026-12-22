// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares compiled IC plans and the outputs published by Composition.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {

        /// <summary>The Standard metadata gate still identifies the unknown header CRC before execution.</summary>
        [Fact]
        public void StandardMergeRetainsUnknownIntegrityBlocker()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = InventorySelection("NT51926", "nt51926-standard-merge-256k");
            IcLayout layout = SelectInventoryRule(Comparison.Products.Catalog, route, inventory).Layout;
            IcLayout unknown = layout with
            {
                Integrity = [.. layout.Integrity.Select(static item => item.Kind == "preserve"
                    ? item with { Kind = "unknown" } : item)],
            };

            Assert.Contains(IcMetadataProjector.UnknownIntegrityErrors(unknown), static error => error.Subject == "integrity.header-crc");
        }

    }

    private sealed class ParityIdentityProcessor : IExternalProcessor
    {
        public ValueTask<ExternalProcessorResult> TransformAsync(ExternalProcessorRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(ExternalProcessorResult.Success(request.InputBytes, [], []));
        }
    }
}
