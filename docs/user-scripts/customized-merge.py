# Copyright (c) 2026. All rights reserved.
"""Synthetic Customized Merge global: reverse three original source bytes."""

from nfc_script import input_bytes, output, region, save

source = input_bytes("source")
assert source == bytes([0x11, 0x22, 0x33])
assert isinstance(source, bytes)  # The helper exposes no writable input view.
flashcode = output("flashcode")
flash = region("flash")  # Explicit synthetic map region, not a firmware inference.
assert len(flashcode) == 32
assert flashcode.tobytes() == flash.tobytes()
flashcode[:3] = source[::-1]  # Requires declared work allowance [0, 3).
assert flash[:3].tobytes() == bytes([0x33, 0x22, 0x11])
save()
