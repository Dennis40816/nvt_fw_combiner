# Copyright (c) 2026. All rights reserved.
"""Customized Merge global example: read an input by mapping name, edit the built image."""

from nfc_script import input_bytes, output, save

# The first mapping row of a fresh Customized Merge window is "customized-merge-map-1".
original = input_bytes("customized-merge-map-1")
built = output("work")
built[2] ^= original[0]
built[3] ^= original[1]
save()
