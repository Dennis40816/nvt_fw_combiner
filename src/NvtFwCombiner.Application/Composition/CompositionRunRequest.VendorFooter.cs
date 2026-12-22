// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunRequest
{
    internal VendorFooterDefinition? VendorFooter { get; private set; }

    internal CompositionRunRequest WithVendorFooter(VendorFooterDefinition footer)
    {
        CompositionRunRequest request = (CompositionRunRequest)MemberwiseClone();
        request.VendorFooter = footer;
        return request;
    }
}
