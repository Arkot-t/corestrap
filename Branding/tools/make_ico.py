"""Packs the PNG frames written by render_assets.js into a multi-size .ico.

usage: python3 make_ico.py <frames directory> <output .ico>
16, 24 and 32 px use the tray variant (thicker gaps); 48 px and up use the full mark.
"""
import io, os, struct, sys
from PIL import Image

FRAMES, TARGET = sys.argv[1], sys.argv[2]

SIZES = [16, 24, 32, 48, 64, 128, 256]

def frame(size):
    variant = "tray" if size <= 32 else "light"
    return Image.open(os.path.join(FRAMES, f"{variant}-{size}.png")).convert("RGBA")

def dib(im):
    w, h = im.size
    px = im.load()
    rows = []
    for y in range(h - 1, -1, -1):  # bottom-up
        row = bytearray()
        for x in range(w):
            r, g, b, a = px[x, y]
            row += bytes((b, g, r, a))
        rows.append(bytes(row))
    xor = b"".join(rows)
    mask_row = ((w + 31) // 32) * 4
    andmask = bytes(mask_row * h)  # all zero: alpha channel carries transparency
    header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, len(xor) + len(andmask), 0, 0, 0, 0)
    return header + xor + andmask

def png(im):
    buf = io.BytesIO()
    im.save(buf, "PNG", optimize=True)
    return buf.getvalue()

def build(path):
    images = []
    for s in SIZES:
        im = frame(s)
        assert im.size == (s, s)
        images.append((s, png(im) if s >= 64 else dib(im)))
    out = bytearray(struct.pack("<HHH", 0, 1, len(images)))
    offset = 6 + 16 * len(images)
    body = bytearray()
    for s, data in images:
        out += struct.pack("<BBBBHHII", 0 if s >= 256 else s, 0 if s >= 256 else s, 0, 0, 1, 32, len(data), offset + len(body))
        body += data
    open(path, "wb").write(bytes(out) + bytes(body))

build(TARGET)
im = Image.open(TARGET)
print("sizes:", sorted(im.info["sizes"]))
for s in SIZES:
    im.size = (s, s)
    f = im.copy().convert("RGBA")
    assert f.getbbox() is not None
print("all frames readable")
