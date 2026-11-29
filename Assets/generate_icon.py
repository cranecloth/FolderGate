# -*- coding: utf-8 -*-
"""Generate FolderGate Windows icon assets from the Tabler folder-lock SVG.

Requires (only for regenerating the icon, not for building the app):
    pip install resvg-py pillow

Outputs:
    Assets/FolderGate-icon.png   256x256 preview
    FolderGate.ico               multi-resolution Windows icon
"""
import io
import os
import struct
import xml.etree.ElementTree as ET

from PIL import Image
from resvg_py import svg_to_bytes

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
SVG_PATH = os.path.join(HERE, "folder-lock.svg")
PNG_PATH = os.path.join(HERE, "FolderGate-icon.png")
ICO_PATH = os.path.join(ROOT, "FolderGate.ico")

SIZES = [16, 24, 32, 48, 64, 128, 256]
NS = "{http://www.w3.org/2000/svg}"

# Thicker strokes and a slightly larger glyph keep the icon legible in the
# system tray, where a plain downscaled 256px rendering becomes muddy.
STROKE = {16: 3.6, 24: 3.1, 32: 2.9, 48: 2.6, 64: 2.45, 128: 2.35, 256: 2.35}
SCALE = {16: 6.4, 24: 6.2, 32: 6.1, 48: 6.0, 64: 6.0, 128: 6.0, 256: 6.0}


def glyph_paths():
    tree = ET.parse(SVG_PATH)
    paths = []
    for node in tree.getroot().iter(NS + "path"):
        d = node.get("d")
        if d:
            paths.append(d.strip())
    if not paths:
        raise RuntimeError("No <path> elements found in " + SVG_PATH)
    return paths


def build_svg(size):
    paths = glyph_paths()
    path_markup = "\n".join(
        '    <path d="%s" />' % d.replace('"', "&quot;") for d in paths
    )
    scale = SCALE[size]
    # The Tabler glyph bounding box is x=3..23, y=3..21 in its 24x24 grid,
    # so its centre is (13, 12). Translate it to the centre of the 256 canvas.
    tx = 128.0 - 13.0 * scale
    ty = 128.0 - 12.0 * scale
    stroke = STROKE[size]
    # Rounded blue tile matching Theme.Accent / AccentHover, with a soft
    # top-left highlight and the Tabler folder-lock glyph centred in white.
    return """<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256">
  <defs>
    <linearGradient id="bg" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#5B84FF"/>
      <stop offset="0.55" stop-color="#3B6EF5"/>
      <stop offset="1" stop-color="#2B59D8"/>
    </linearGradient>
    <linearGradient id="shine" x1="0" y1="0" x2="0.8" y2="1">
      <stop offset="0" stop-color="#FFFFFF" stop-opacity="0.20"/>
      <stop offset="1" stop-color="#FFFFFF" stop-opacity="0"/>
    </linearGradient>
  </defs>
  <rect x="4" y="4" width="248" height="248" rx="56" fill="url(#bg)"/>
  <rect x="8" y="8" width="240" height="240" rx="52" fill="url(#shine)"/>
  <g transform="translate(%.1f %.1f) scale(%.2f)" fill="none" stroke="#FFFFFF"
     stroke-width="%.2f" stroke-linecap="round" stroke-linejoin="round">
%s
  </g>
</svg>
""" % (tx, ty, scale, stroke, path_markup)


def render_png(size):
    return svg_to_bytes(
        svg_string=build_svg(size),
        width=size,
        height=size,
        shape_rendering="geometric_precision",
        image_rendering="optimize_quality",
    )


def write_ico(images):
    """Write a PNG-compressed ICO with one purpose-rendered image per size."""
    count = len(images)
    data = bytearray(struct.pack("<HHH", 0, 1, count))
    offset = 6 + 16 * count
    entries = []
    for size, png in images:
        byte_size = 0 if size == 256 else size
        entries.append(
            struct.pack("<BBBBHHII", byte_size, byte_size, 0, 0, 1, 32, len(png), offset)
        )
        offset += len(png)
    data.extend(b"".join(entries))
    for _, png in images:
        data.extend(png)
    with open(ICO_PATH, "wb") as f:
        f.write(data)


def main():
    images = []
    preview = None
    for size in SIZES:
        png = render_png(size)
        images.append((size, png))
        if size == 256:
            preview = Image.open(io.BytesIO(png)).convert("RGBA")

    preview.save(PNG_PATH)
    write_ico(images)

    with Image.open(ICO_PATH) as check:
        actual = sorted(check.ico.sizes())
    print("PNG:", PNG_PATH)
    print("ICO:", ICO_PATH, "sizes:", actual)


if __name__ == "__main__":
    main()
