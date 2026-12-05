#!/usr/bin/env python3
"""Generates the FamilyNest app icon for Android and iOS from one design.

A white location pin on the brand green, with a family (two parents and a
child) inside the pin and a "ping" ring under its tip.

    python3 scripts/generate-app-icon.py [--preview out.png]

Writes:
- Android adaptive icon (API 26+): a vector drawable foreground, the brand
  color background, and mipmap-anydpi-v26/ic_launcher(_round).xml.
- Android PNG fallbacks (API 24-25): mipmap-*/ic_launcher(_round).png.
- iOS: every size in AppIcon.appiconset, plus Contents.json.

Requires Pillow (python3-pil). Coordinates use the 108x108 adaptive icon
canvas; launchers show the central 72x72 and may mask it to a circle, so the
artwork stays within the 66-unit safe circle around the center.
"""

import json
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent / "mobile"
RES = ROOT / "android/app/src/main/res"
IOS = ROOT / "ios/FamilyNest/Images.xcassets/AppIcon.appiconset"

GREEN = "#2E7D5B"  # colors.primary in src/components/theme.ts
WHITE = "#FFFFFF"
CANVAS = 108

# Pin: a circle (the head) narrowing to a tip below it.
PIN_CENTER = (54.0, 46.0)
PIN_RADIUS = 23.0
PIN_TIP = (54.0, 80.0)

# Ping ring around the tip: an ellipse outline.
RING = {"cx": 54.0, "cy": 81.0, "rx": 12.0, "ry": 3.6, "width": 2.2}


def arc_points(cx, cy, r, start, end, steps=64):
    """Points on a circle from angle start to end (radians, clockwise in
    screen coordinates since y points down)."""
    return [
        (cx + r * math.cos(start + (end - start) * i / steps),
         cy + r * math.sin(start + (end - start) * i / steps))
        for i in range(steps + 1)
    ]


def pin_shape():
    """Returns (polygon points, vector path) for the pin outline."""
    cx, cy = PIN_CENTER
    tx, ty = PIN_TIP
    d = ty - cy
    # Tangent points from the tip to the circle.
    a = math.acos(PIN_RADIUS / d)
    down = math.pi / 2  # direction from the center to the tip
    right = down - a
    left = down + a
    p_right = (cx + PIN_RADIUS * math.cos(right), cy + PIN_RADIUS * math.sin(right))
    p_left = (cx + PIN_RADIUS * math.cos(left), cy + PIN_RADIUS * math.sin(left))
    # Around the top from the left tangent point to the right one.
    points = [PIN_TIP] + arc_points(cx, cy, PIN_RADIUS, left, right + 2 * math.pi)
    path = (
        f"M{fmt(tx)},{fmt(ty)} L{fmt(p_left[0])},{fmt(p_left[1])} "
        f"A{fmt(PIN_RADIUS)},{fmt(PIN_RADIUS)} 0 1,1 {fmt(p_right[0])},{fmt(p_right[1])} Z"
    )
    return points, path


def person(cx, head_y, head_r, shoulder_w, body_bottom):
    """A head and a body with a rounded top (shoulders)."""
    body_top = head_y + head_r * 1.55
    half = shoulder_w / 2
    rad = half  # a semicircular top
    shoulders_y = body_top + rad
    head = ("circle", cx, head_y, head_r)
    body_points = (
        [(cx - half, body_bottom), (cx - half, shoulders_y)]
        + arc_points(cx, shoulders_y, rad, math.pi, 2 * math.pi)
        + [(cx + half, body_bottom)]
    )
    body_path = (
        f"M{fmt(cx - half)},{fmt(body_bottom)} L{fmt(cx - half)},{fmt(shoulders_y)} "
        f"A{fmt(rad)},{fmt(rad)} 0 0,1 {fmt(cx + half)},{fmt(shoulders_y)} "
        f"L{fmt(cx + half)},{fmt(body_bottom)} Z"
    )
    return [head, ("polygon", body_points, body_path)]


def grow(shape, by):
    """The same shape enlarged by `by` units (for the child's white outline)."""
    if shape[0] == "circle":
        _, cx, cy, r = shape
        return ("circle", cx, cy, r + by)
    _, points, _ = shape
    xs = [p[0] for p in points]
    cx = (min(xs) + max(xs)) / 2
    top = min(p[1] for p in points)
    bottom = max(p[1] for p in points)
    half = (max(xs) - min(xs)) / 2 + by
    shoulders_y = top + half
    grown = (
        [(cx - half, bottom), (cx - half, shoulders_y)]
        + arc_points(cx, shoulders_y, half, math.pi, 2 * math.pi)
        + [(cx + half, bottom)]
    )
    path = (
        f"M{fmt(cx - half)},{fmt(bottom)} L{fmt(cx - half)},{fmt(shoulders_y)} "
        f"A{fmt(half)},{fmt(half)} 0 0,1 {fmt(cx + half)},{fmt(shoulders_y)} "
        f"L{fmt(cx + half)},{fmt(bottom)} Z"
    )
    return ("polygon", grown, path)


def fmt(value):
    return f"{value:.2f}".rstrip("0").rstrip(".")


def layers():
    """(color, shape) pairs, painted in order on top of the background."""
    pin_points, pin_path = pin_shape()
    # The family sits in the pin head; bodies end above the head's bottom.
    parent_left = person(45.0, 36.5, 4.4, 11.0, 58.0)
    parent_right = person(63.0, 36.5, 4.4, 11.0, 58.0)
    child = person(54.0, 45.5, 3.5, 8.6, 58.0)
    out = [(WHITE, ("polygon", pin_points, pin_path))]
    out += [(GREEN, shape) for shape in parent_left + parent_right]
    # A white outline separates the child from the parents behind it.
    out += [(WHITE, grow(shape, 1.6)) for shape in child]
    out += [(GREEN, shape) for shape in child]
    return out


# ---------------------------------------------------------------- raster


def render(size, region=(0, CANVAS), background="square", supersample=4):
    """Renders the canvas region [lo, hi] (both axes) to a size x size PNG.
    background: "square" (full bleed), "rounded", "circle" or None."""
    lo, hi = region
    px = size * supersample
    scale = px / (hi - lo)
    to_px = lambda x, y: ((x - lo) * scale, (y - lo) * scale)  # noqa: E731

    image = Image.new("RGBA", (px, px), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    if background == "square":
        draw.rectangle([0, 0, px, px], fill=GREEN)
    elif background == "rounded":
        draw.rounded_rectangle([0, 0, px - 1, px - 1], radius=px * 0.18, fill=GREEN)
    elif background == "circle":
        draw.ellipse([0, 0, px - 1, px - 1], fill=GREEN)

    ring = RING
    w = ring["width"] * scale
    x0, y0 = to_px(ring["cx"] - ring["rx"], ring["cy"] - ring["ry"])
    x1, y1 = to_px(ring["cx"] + ring["rx"], ring["cy"] + ring["ry"])
    draw.ellipse([x0, y0, x1, y1], outline=WHITE, width=max(1, round(w)))

    for color, shape in layers():
        if shape[0] == "circle":
            _, cx, cy, r = shape
            ax, ay = to_px(cx - r, cy - r)
            bx, by = to_px(cx + r, cy + r)
            draw.ellipse([ax, ay, bx, by], fill=color)
        else:
            draw.polygon([to_px(x, y) for x, y in shape[1]], fill=color)

    if background == "circle":
        # Clip anything outside the circle (the ring can reach the edge).
        mask = Image.new("L", (px, px), 0)
        ImageDraw.Draw(mask).ellipse([0, 0, px - 1, px - 1], fill=255)
        image.putalpha(Image.composite(image.getchannel("A"), mask, mask))
    return image.resize((size, size), Image.LANCZOS)


# ---------------------------------------------------------------- vector


def vector_foreground():
    paths = []
    ring = RING
    # The ring as a stroked ellipse path (two arcs).
    cx, cy, rx, ry = ring["cx"], ring["cy"], ring["rx"], ring["ry"]
    paths.append(
        f'    <path android:strokeColor="{WHITE}" android:strokeWidth="{fmt(ring["width"])}" '
        f'android:fillColor="#00000000"\n'
        f'        android:pathData="M{fmt(cx - rx)},{fmt(cy)} '
        f"A{fmt(rx)},{fmt(ry)} 0 1,0 {fmt(cx + rx)},{fmt(cy)} "
        f'A{fmt(rx)},{fmt(ry)} 0 1,0 {fmt(cx - rx)},{fmt(cy)} Z" />'
    )
    for color, shape in layers():
        if shape[0] == "circle":
            _, x, y, r = shape
            data = (
                f"M{fmt(x - r)},{fmt(y)} A{fmt(r)},{fmt(r)} 0 1,0 {fmt(x + r)},{fmt(y)} "
                f"A{fmt(r)},{fmt(r)} 0 1,0 {fmt(x - r)},{fmt(y)} Z"
            )
        else:
            data = shape[2]
        paths.append(f'    <path android:fillColor="{color}"\n        android:pathData="{data}" />')
    return (
        "<!-- Generated by scripts/generate-app-icon.py; edit that instead. -->\n"
        '<vector xmlns:android="http://schemas.android.com/apk/res/android"\n'
        f'    android:width="{CANVAS}dp" android:height="{CANVAS}dp"\n'
        f'    android:viewportWidth="{CANVAS}" android:viewportHeight="{CANVAS}">\n'
        + "\n".join(paths)
        + "\n</vector>\n"
    )


ADAPTIVE = """<?xml version="1.0" encoding="utf-8"?>
<!-- Generated by scripts/generate-app-icon.py. -->
<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
    <background android:drawable="@color/ic_launcher_background" />
    <foreground android:drawable="@drawable/ic_launcher_foreground" />
</adaptive-icon>
"""

BACKGROUND_COLOR = f"""<?xml version="1.0" encoding="utf-8"?>
<!-- Generated by scripts/generate-app-icon.py. -->
<resources>
    <color name="ic_launcher_background">{GREEN}</color>
</resources>
"""

# Legacy launchers show what adaptive icons show: the central 72 units.
LEGACY_REGION = (18, 90)
DENSITIES = {"mdpi": 48, "hdpi": 72, "xhdpi": 96, "xxhdpi": 144, "xxxhdpi": 192}
IOS_ICONS = [  # (points, scale, idiom)
    (20, 2, "iphone"), (20, 3, "iphone"), (29, 2, "iphone"), (29, 3, "iphone"),
    (40, 2, "iphone"), (40, 3, "iphone"), (60, 2, "iphone"), (60, 3, "iphone"),
    (1024, 1, "ios-marketing"),
]


def main():
    if "--preview" in sys.argv:
        out = Path(sys.argv[sys.argv.index("--preview") + 1])
        sheet = Image.new("RGBA", (3 * 300 + 40, 340), "#E9ECEA")
        for i, bg in enumerate(["rounded", "circle", "square"]):
            sheet.alpha_composite(render(280, LEGACY_REGION, bg), (20 + i * 300, 30))
        sheet.save(out)
        print(f"preview: {out}")
        return

    (RES / "drawable/ic_launcher_foreground.xml").write_text(vector_foreground())
    (RES / "values/ic_launcher_background.xml").write_text(BACKGROUND_COLOR)
    anydpi = RES / "mipmap-anydpi-v26"
    anydpi.mkdir(exist_ok=True)
    for name in ("ic_launcher.xml", "ic_launcher_round.xml"):
        (anydpi / name).write_text(ADAPTIVE)
    for density, size in DENSITIES.items():
        folder = RES / f"mipmap-{density}"
        render(size, LEGACY_REGION, "rounded").save(folder / "ic_launcher.png")
        render(size, LEGACY_REGION, "circle").save(folder / "ic_launcher_round.png")

    images = []
    for points, scale, idiom in IOS_ICONS:
        name = f"icon-{points}@{scale}x.png"
        # iOS icons must be opaque; the system rounds the corners.
        render(points * scale, LEGACY_REGION, "square").convert("RGB").save(IOS / name)
        images.append({
            "filename": name, "idiom": idiom,
            "scale": f"{scale}x", "size": f"{points}x{points}",
        })
    contents = {"images": images, "info": {"author": "xcode", "version": 1}}
    (IOS / "Contents.json").write_text(json.dumps(contents, indent=2) + "\n")
    print("Android and iOS icons written.")


if __name__ == "__main__":
    main()
