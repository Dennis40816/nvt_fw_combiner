# Copyright (c) 2026. All rights reserved.
"""Synthetic example: the caller must declare a writable region named demo."""

from nfc_script import field, region, save, warn

demo = region("demo")
demo[0] = 0x42
if field("demo.version") is None:
    warn("The demo version could not be read.", region="demo")
save()
