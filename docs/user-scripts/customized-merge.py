# Copyright (c) 2026. All rights reserved.
"""Synthetic global example: payload binding, work output, writable work [2, 4)."""

from nfc_script import input_bytes, output, save

original = input_bytes("payload")
built = output("work")
built[2] ^= original[0]
built[3] ^= original[1]
save()
