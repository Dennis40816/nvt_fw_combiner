// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunRequest
{
    private VendorFooterDefinition? _vendorFooter;

    internal VendorFooterDefinition? VendorFooter
    {
        get => _vendorFooter;
        init => _vendorFooter = value;
    }

    internal CompositionRunRequest WithVendorFooter(VendorFooterDefinition footer)
    {
        CompositionRunRequest request = (CompositionRunRequest)MemberwiseClone();
        request._vendorFooter = footer;
        return request;
    }
}
