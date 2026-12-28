# SPDX-License-Identifier: GPL-3.0-or-later
"""Draws app/PadDock.ico: Rivet's face as original 16x16 pixel art, enlarged by whole pixels. Usage: python make-icon.py"""
import pathlib, struct, zlib

LEFT_HALF = """
.KK.....
.KFK....
.KPFKKKK
.KPFFFFF
KKSSSKFF
KSBWBSKK
KSBBBSKK
KFSSSFFF
KFFFFFFF
KFFWKFFF
KFFGKFFF
KDFFFCCP
KFFCCKCK
KDFCCCKC
.KKFFFFF
...KKKKK
""".split()
COLORS = {".": (0, 0, 0, 0), "K": (16, 16, 24, 255), "F": (240, 152, 80, 255), "D": (168, 80, 16, 255), "P": (248, 128, 144, 255),
          "S": (150, 150, 180, 255), "B": (60, 188, 252, 255), "W": (248, 248, 248, 255), "G": (0, 168, 68, 255), "C": (252, 224, 176, 255)}
ART = [row + row[::-1] for row in LEFT_HALF]
assert len(ART) == 16 and all(len(row) == 16 for row in ART)


def image(size):
    pixels = [[COLORS[ART[y * 16 // size][x * 16 // size]] for x in range(size)] for y in range(size)]
    if size == 256:  # Windows expects PNG for the largest size
        chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
        raw = b"".join(b"\0" + b"".join(bytes(p) for p in row) for row in pixels)
        return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    body = b"".join(bytes((b, g, r, a)) for row in reversed(pixels) for r, g, b, a in row)
    mask = b"".join(sum((row[x][3] == 0) << (size - 1 - x) for x in range(size)).to_bytes(size // 8, "big").ljust((size + 31) // 32 * 4, b"\0") for row in reversed(pixels))
    return struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, len(body) + len(mask), 0, 0, 0, 0) + body + mask


sizes = [16, 32, 48, 64, 128, 256]
images = [image(s) for s in sizes]
offset, entries = 6 + 16 * len(sizes), b""
for s, data in zip(sizes, images):
    entries += struct.pack("<BBBBHHII", s % 256, s % 256, 0, 0, 1, 32, len(data), offset)
    offset += len(data)
(pathlib.Path(__file__).parent / "PadDock.ico").write_bytes(struct.pack("<HHH", 0, 1, len(sizes)) + entries + b"".join(images))
