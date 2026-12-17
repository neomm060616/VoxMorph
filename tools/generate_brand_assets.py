#!/usr/bin/env python3
"""Generate VoxMorph app and tray ICOs from assets/brand/mark.svg.

Requires Pillow. Run from any directory:
  python tools/generate_brand_assets.py

The SVG is the vector master. Each ICO frame is rendered directly from the
SVG at its target size with supersampling; no source bitmap is resized.
"""
from __future__ import annotations

import hashlib
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

try:
    from PIL import Image, ImageDraw
except ImportError:
    sys.stderr.write("Pillow is required: python -m pip install Pillow\n")
    raise

ROOT = Path(__file__).resolve().parents[1]
MASTER = ROOT / "assets" / "brand" / "mark.svg"
APP_ICON = ROOT / "src" / "VoxMorph.ico"
TRAY_ICONS = {
    "traydark": ROOT / "src" / "TrayDark.ico",
    "traylight": ROOT / "src" / "TrayLight.ico",
    "traycontrast": ROOT / "src" / "TrayContrast.ico",
}
MANIFEST = ROOT / "assets" / "brand" / "generated.sha256"
APP_SIZES = (16, 20, 24, 32, 40, 48, 64, 96, 128, 256)
TRAY_SIZES = (16, 20, 24, 32)
PALETTES = {
    "app": None,
    "traydark": {"bg": "#102543", "bar": "#EAF2FF"},
    "traylight": {"bg": "#F4F7FB", "bar": "#0B1A31"},
    "traycontrast": {"bg": "#000000", "bar": "#FFFFFF"},
}
SUPERSAMPLE = 8


def rgba(value: str):
    value = value.strip().lstrip("#")
    if len(value) == 6:
        value += "FF"
    if len(value) != 8:
        raise ValueError(f"unsupported color {value!r}")
    return tuple(int(value[i : i + 2], 16) for i in range(0, 8, 2))


def read_shapes():
    root = ET.parse(MASTER).getroot()
    view = [float(x) for x in root.attrib.get("viewBox", "0 0 40 40").replace(",", " ").split()]
    if len(view) != 4:
        raise ValueError("mark.svg must have a four-number viewBox")
    shapes = []
    for el in root.iter():
        if el.tag.rsplit("}", 1)[-1] != "rect":
            continue
        attrs = el.attrib
        ident = attrs.get("id", "")
        classes = set((attrs.get("class") or "").split())
        role = "bg" if ident == "bg" else "bar" if any(c.startswith("bar-") for c in classes) else "other"
        shapes.append({
            "role": role,
            "x": float(attrs.get("x", "0")),
            "y": float(attrs.get("y", "0")),
            "w": float(attrs["width"]),
            "h": float(attrs["height"]),
            "rx": float(attrs.get("rx", attrs.get("ry", "0"))),
            "fill": attrs.get("fill"),
        })
    if not shapes:
        raise ValueError("mark.svg contains no rect shapes")
    return view, shapes


def render(size: int, palette_name: str, view, shapes) -> Image.Image:
    vx, vy, vw, vh = view
    scale = SUPERSAMPLE
    canvas = Image.new("RGBA", (size * scale, size * scale), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)
    overrides = PALETTES[palette_name]
    for shape in shapes:
        fill = shape["fill"]
        if overrides is not None:
            if shape["role"] == "bg":
                fill = overrides["bg"]
            elif shape["role"] == "bar":
                fill = overrides["bar"]
        if not fill:
            continue

        x0 = round((shape["x"] - vx) * (size * scale / vw))
        y0 = round((shape["y"] - vy) * (size * scale / vh))
        x1 = round((shape["x"] + shape["w"] - vx) * (size * scale / vw)) - 1
        y1 = round((shape["y"] + shape["h"] - vy) * (size * scale / vh)) - 1
        radius = round(shape["rx"] * (size * scale / min(vw, vh)))
        draw.rounded_rectangle((x0, y0, x1, y1), radius=radius, fill=rgba(fill))
    return canvas.resize((size, size), Image.Resampling.LANCZOS)


def save_ico(path: Path, images: dict[int, Image.Image], sizes):
    largest = max(sizes)
    base = images[largest]
    append = [images[s] for s in sizes if s < largest]
    base.save(
        path,
        format="ICO",
        sizes=[(s, s) for s in sizes],
        append_images=append,
    )


def main():
    view, shapes = read_shapes()
    rendered = {
        palette: {s: render(s, palette, view, shapes) for s in APP_SIZES}
        for palette in PALETTES
    }
    save_ico(APP_ICON, rendered["app"], APP_SIZES)
    for palette, path in TRAY_ICONS.items():
        save_ico(path, rendered[palette], TRAY_SIZES)
    files = [APP_ICON, *TRAY_ICONS.values()]
    lines = []
    for file in files:
        digest = hashlib.sha256(file.read_bytes()).hexdigest()
        lines.append(f"{digest}  {file.relative_to(ROOT).as_posix()}")
    MANIFEST.write_text("\n".join(lines) + "\n", encoding="utf-8")
    for line in lines:
        print(line)


if __name__ == "__main__":
    main()
