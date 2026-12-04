// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceRefusal? ValidateDeclaredAssociation()
    {
        return Publication.ValidateDeclaredAssociation();
    }
}
