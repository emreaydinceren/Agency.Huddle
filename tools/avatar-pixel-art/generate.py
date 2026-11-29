"""Generate the bundled Avatar Library: 252 illustrated avatars, their PNGs and master.json.

Each gender x skin group holds 42 avatars (PER_GROUP), six in each outfit colour. A group first
holds every covered look (covered_looks()): each hair colour the skin allows, in each hair length,
with and without glasses, and for men a bald head with and without. The rest are dealt by the
hair colour weights (HAIR_COLOR_COUNTS) and the length, glasses and facial hair ratios. Every
allocation uses exact counts and a seeded shuffle, so the same script always produces the same
files. Last passes swap outfits, frame colours or facial hair to remove colour clashes and
duplicate accessible names, never touching a covered look.

Each avatar is a portrait in the style of a 3D-animated film: soft shading, big eyes, rounded
forms. It is drawn with Pillow alone, four times oversize and scaled down, so the edges are smooth
and no SVG renderer is needed.

Usage (from the repository root):

    python tools/avatar-pixel-art/generate.py
    python tools/avatar-pixel-art/generate.py --svg-dir <folder> --sheet <file.png>

See README.md beside this file.
"""
import argparse
import collections
import json
import math
import random
import re
import sys
import zlib
from pathlib import Path

from PIL import Image, ImageDraw

PNG_SIDE = 256            # BundledAvatarLibraryTests pins 256 x 256
SUPERSAMPLE = 4           # drawn at 4 x PNG_SIDE, then scaled down, for smooth edges
VIEW = (0, 26, 240, 240)  # the square of the 240-wide drawing space a PNG shows: head and shoulders
SEED = 20261111           # changing it reshuffles hair, glasses and facial hair
GENERATED = "2026-11-29"  # written into master.json; bump it when the art changes
OUTLINE = "#2a1f2d"       # lids, lashes and the darkest accents
WHITE = "#ffffff"

REPO = Path(__file__).resolve().parents[2]
DEFAULT_OUT = REPO / "src" / "Huddle.App" / "AvatarLibrary"

# name -> (skin_tone written to master.json, base, shade, mouth, blush).
# skin_tone uses the words SkinGroups.cs already maps to the picker's Light / Tan / Dark buttons.
SKINS = {
    "fair": ("fair", "#f8d9c4", "#e0ab8b", "#b8484f", "#f19c9c"),
    "olive": ("tan", "#c99a6b", "#9c6e42", "#9a3f3f", "#d9785f"),
    # Warm and mid-dark, as measured off photos of dark-skinned faces in even light, with a lip darker than the skin.
    "darker": ("dark", "#a0684a", "#6f412c", "#6e3530", "#9a5640"),
}
# Light on the forehead and the cheekbones, which gives a dark face its shape; fair and olive faces get a blush.
HIGHLIGHTS = {"darker": "#bc8768"}
HAIRS = {  # base, highlight, dark
    "blonde": ("#e2b650", "#f5d98a", "#b8892c"),
    "brown": ("#7a4a2a", "#a0673d", "#55321b"),
    "black": ("#1e1b1e", "#433b46", "#0f0d10"),
    "red": ("#a8482a", "#cf6a3c", "#6e2a17"),  # copper, not orange
}
OUTFITS = {  # base, shade, light accent
    "black": ("#2e2e35", "#1c1c21", "#4a4a55"),
    "blue": ("#3b6fc4", "#2a539a", "#6a98e0"),
    "red": ("#c8413b", "#9a2e2a", "#e8706a"),
    "pink": ("#e98aa0", "#c86a83", "#f6b3c3"),
    "white": ("#f2f2ee", "#c9ccd2", "#ffffff"),
    "beige": ("#d9c3a0", "#b8a07c", "#ecdcc0"),
    "gray": ("#8a8f99", "#6b707a", "#aab0ba"),
}
FRAMES = {"red": "#c0392b", "blue": "#2f6fd0", "silver": "#a9b4c2"}  # no black: it fused with dark hair and brows
# A frame must stand off the skin in brightness, not only in hue: silver is darker on fair and tan skin, and red
# brighter on darker skin.
FRAME_OVERRIDES = {("silver", "fair"): "#8f9bab", ("silver", "olive"): "#6f7b8c", ("silver", "darker"): "#8f9bab",
                   ("red", "darker"): "#e0524a"}
# Eye colours by skin. The iris is not in master.json: it is picked from the file name (eye_colour()), so it never
# moves another avatar's look.
EYES = {
    "fair": ("#4a78b0", "#3f7a4a", "#7a6a2a", "#5a3a1f", "#5d7f99"),
    "olive": ("#5a3a1f", "#6e5a28", "#3b2416", "#4a6b3a"),
    "darker": ("#3b2416", "#4a2a18", "#5a3a1f"),
}


def frame_colour(frame, skin_name):
    """The frame colour for this skin: FRAMES, or the per-skin tone where FRAME_OVERRIDES has one."""
    return FRAME_OVERRIDES.get((frame, skin_name), FRAMES[frame])


PER_GROUP = len(OUTFITS) * 6  # avatars per gender x skin: 42, so 2 x 3 x 42 = 252 in all
COVERED_LENGTHS = ("short", "medium", "long")  # every one of these, per hair colour, with and without glasses
# Relative weights for the avatars left after the covered looks. Weighted so the hair is believable for the
# skin: natural red hair is rare outside fair skin, and blonde is rare on darker skin. A zero means the skin
# never has that colour, so it is not a covered look either.
HAIR_COLOR_COUNTS = {
    "fair": {"blonde": 5, "brown": 6, "black": 4, "red": 6},
    "olive": {"blonde": 3, "brown": 8, "black": 8, "red": 2},
    "darker": {"blonde": 1, "brown": 8, "black": 12, "red": 0},
}
HAIR_LENGTH_RATIOS = {  # bald is a shaved head: no hair on the skull, only brows and facial hair
    "m": [("short", 0.45), ("medium", 0.2), ("long", 0.15), ("bald", 0.2)],
    "f": [("short", 0.25), ("medium", 0.35), ("long", 0.4)],
}
GLASSES_RATIOS = [("none", 0.4), ("red", 0.2), ("blue", 0.2), ("silver", 0.2)]
# Men only. A full beard always has a mustache; "goatee mustache" is a goatee joined to a mustache round the mouth.
FACIAL_HAIR_RATIOS = [("none", 0.4), ("mustache", 0.1), ("beard", 0.25), ("goatee", 0.1), ("goatee mustache", 0.15)]
WITH_MUSTACHE = {"mustache", "beard", "goatee mustache"}  # each draws a mustache and moves the mouth down


# ---------- colour ----------
def rgb(col):
    return tuple(int(col[k:k + 2], 16) for k in (1, 3, 5))


def mix(a, b, t):
    """Blend two '#rrggbb' colours: t = 0 gives a, t = 1 gives b."""
    return "#" + "".join(f"{round(int(a[k:k + 2], 16) * (1 - t) + int(b[k:k + 2], 16) * t):02x}" for k in (1, 3, 5))


def luma(col):
    """Perceived brightness of a '#rrggbb' colour, 0 to 255."""
    r, g, b = rgb(col)
    return 0.299 * r + 0.587 * g + 0.114 * b


def facial_tones(hair_name, skin_name):
    """(main, light) for brows and facial hair: the hair colour, stepped darker until it stands off the skin.

    Black never goes past its own base. Blonde is a shade darker than the hair on fair skin, and the hair's dark
    tone deepened on tan and darker skin, where the lighter shade sank into the face.
    """
    skin_base = SKINS[skin_name][1]
    base, _, dark = HAIRS[hair_name]
    if hair_name == "blonde":
        if skin_name == "fair":
            return mix(base, dark, 0.5), base
        return mix(dark, OUTLINE, 0.2), mix(base, dark, 0.3)
    if hair_name == "black":
        main = base
    else:
        for main in (base, dark, mix(dark, OUTLINE, 0.5)):
            if abs(luma(main) - luma(skin_base)) >= 70:
                break
    return main, mix(main, skin_base, 0.45 if hair_name == "black" else 0.3)


def eye_colour(avatar):
    """The iris: one of the skin's EYES, picked by a checksum of the file name, so a rerun never changes it."""
    choices = EYES[avatar["skin"]]
    return choices[zlib.crc32(avatar["file"].encode("ascii")) % len(choices)]


# ---------- paths ----------
def bezier(p0, p1, p2, p3, steps=18):
    return [(((1 - t) ** 3) * p0[0] + 3 * ((1 - t) ** 2) * t * p1[0] + 3 * (1 - t) * t * t * p2[0] + t ** 3 * p3[0],
             ((1 - t) ** 3) * p0[1] + 3 * ((1 - t) ** 2) * t * p1[1] + 3 * (1 - t) * t * t * p2[1] + t ** 3 * p3[1])
            for t in (i / steps for i in range(1, steps + 1))]


def path(d):
    """Points along an SVG-like path: M, L, C and Q with absolute coordinates, Z to close. Curves are flattened."""
    tokens = re.findall(r"[MLCQZ]|-?\d*\.?\d+", d)
    points, i, cmd = [], 0, None
    while i < len(tokens):
        if tokens[i].isalpha():
            cmd = tokens[i]
            i += 1
            if cmd == "Z":
                continue
        nums = [float(n) for n in tokens[i:i + {"M": 2, "L": 2, "C": 6, "Q": 4}[cmd]]]
        i += len(nums)
        if cmd in ("M", "L"):
            points.append((nums[0], nums[1]))
        elif cmd == "C":
            points += bezier(points[-1], (nums[0], nums[1]), (nums[2], nums[3]), (nums[4], nums[5]))
        else:  # Q, raised to a cubic
            p0, q, p3 = points[-1], (nums[0], nums[1]), (nums[2], nums[3])
            points += bezier(p0, (p0[0] + 2 / 3 * (q[0] - p0[0]), p0[1] + 2 / 3 * (q[1] - p0[1])),
                             (p3[0] + 2 / 3 * (q[0] - p3[0]), p3[1] + 2 / 3 * (q[1] - p3[1])), p3)
    return points


def ellipse(cx, cy, rx, ry, rotate=0.0, steps=48):
    a = math.radians(rotate)
    return [(cx + rx * math.cos(t) * math.cos(a) - ry * math.sin(t) * math.sin(a),
             cy + rx * math.cos(t) * math.sin(a) + ry * math.sin(t) * math.cos(a))
            for t in (2 * math.pi * i / steps for i in range(steps))]


def rounded_rect(x, y, w, h, r):
    return path(f"M{x + r},{y} L{x + w - r},{y} Q{x + w},{y} {x + w},{y + r} L{x + w},{y + h - r} "
                f"Q{x + w},{y + h} {x + w - r},{y + h} L{x + r},{y + h} Q{x},{y + h} {x},{y + h - r} "
                f"L{x},{y + r} Q{x},{y} {x + r},{y} Z")


def mirror(points):
    """The same shape reflected across the face's centre line (x = 120)."""
    return [(240 - x, y) for x, y in points]


# ---------- the painter ----------
class Linear:
    """A linear gradient across a shape's bounding box, from (x1, y1) to (x2, y2) as fractions of it."""

    def __init__(self, x1, y1, x2, y2, stops):
        self.x1, self.y1, self.x2, self.y2, self.stops = x1, y1, x2, y2, stops

    def t(self, u, v):
        dx, dy = self.x2 - self.x1, self.y2 - self.y1
        return ((u - self.x1) * dx + (v - self.y1) * dy) / (dx * dx + dy * dy)

    def svg(self, gid):
        return (f'<linearGradient id="{gid}" x1="{self.x1}" y1="{self.y1}" x2="{self.x2}" y2="{self.y2}">'
                + "".join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in self.stops) + "</linearGradient>")


class Radial:
    """A radial gradient over a shape's bounding box, centred at (cx, cy) with radius r, all fractions of it."""

    def __init__(self, cx, cy, r, stops):
        self.cx, self.cy, self.r, self.stops = cx, cy, r, stops

    def t(self, u, v):
        return math.hypot(u - self.cx, v - self.cy) / self.r

    def svg(self, gid):
        return (f'<radialGradient id="{gid}" cx="{self.cx}" cy="{self.cy}" r="{self.r}">'
                + "".join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in self.stops) + "</radialGradient>")


def colour_at(stops, t):
    t = min(1.0, max(0.0, t))
    for (o0, c0), (o1, c1) in zip(stops, stops[1:]):
        if t <= o1:
            return rgb(mix(c0, c1, 0 if o1 == o0 else (t - o0) / (o1 - o0)))
    return rgb(stops[-1][1])


class Painter:
    """Paints filled shapes and round-capped strokes in the 240-wide drawing space, in order: later ones cover
    earlier ones. Records every operation too, so the same avatar can be written as an SVG."""

    def __init__(self):
        self.scale = PNG_SIDE * SUPERSAMPLE / VIEW[2]
        side = PNG_SIDE * SUPERSAMPLE
        self.image = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        self.ops = []

    def to_px(self, points):
        return [((x - VIEW[0]) * self.scale, (y - VIEW[1]) * self.scale) for x, y in points]

    def fill(self, points, paint, opacity=1.0):
        self.ops.append(("fill", points, paint, opacity))
        px = self.to_px(points)
        self._composite(px, paint, opacity, lambda draw, offset: draw.polygon(offset, fill=255))

    def stroke(self, points, colour, width, opacity=1.0):
        self.ops.append(("stroke", points, colour, opacity, width))
        px = self.to_px(points)
        w = width * self.scale
        pad = w

        def draw_line(draw, offset):
            draw.line(offset, fill=255, width=round(w), joint="curve")
            for x, y in (offset[0], offset[-1]):
                draw.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=255)

        self._composite(px, colour, opacity, draw_line, pad)

    def _composite(self, px, paint, opacity, draw_mask, pad=2.0):
        x0 = max(0, math.floor(min(x for x, _ in px) - pad))
        y0 = max(0, math.floor(min(y for _, y in px) - pad))
        x1 = min(self.image.width, math.ceil(max(x for x, _ in px) + pad))
        y1 = min(self.image.height, math.ceil(max(y for _, y in px) + pad))
        if x1 <= x0 or y1 <= y0:
            return
        mask = Image.new("L", (x1 - x0, y1 - y0), 0)
        draw_mask(ImageDraw.Draw(mask), [(x - x0, y - y0) for x, y in px])
        if opacity < 1:
            mask = mask.point(lambda a: round(a * opacity))
        if isinstance(paint, str):
            layer = Image.new("RGBA", mask.size, rgb(paint) + (255,))
        else:
            layer = gradient_layer(paint, px, (x0, y0), mask.size)
        self.image.paste(layer, (x0, y0), mask)

    def png(self):
        """The finished picture at PNG_SIDE, scaled down with premultiplied alpha so edges keep their colour.

        Full RGBA, never a palette: quantising to 256 colours left blotches on the skin and bands on the tops.
        """
        return self.image.convert("RGBa").resize((PNG_SIDE, PNG_SIDE), Image.Resampling.LANCZOS).convert("RGBA")


def gradient_layer(paint, px, origin, size):
    """The gradient over the shape's own bounding box, computed coarse and scaled up: it is smooth anyway."""
    bx0, by0 = min(x for x, _ in px), min(y for _, y in px)
    bw, bh = max(1.0, max(x for x, _ in px) - bx0), max(1.0, max(y for _, y in px) - by0)
    coarse = 48
    small = Image.new("RGB", (coarse, coarse))
    small.putdata([colour_at(paint.stops, paint.t((i + 0.5) / coarse, (j + 0.5) / coarse))
                   for j in range(coarse) for i in range(coarse)])
    box = small.resize((max(1, round(bw)), max(1, round(bh))), Image.Resampling.BILINEAR)
    layer = Image.new("RGBA", size, rgb(paint.stops[-1][1]) + (255,))
    layer.paste(box, (round(bx0 - origin[0]), round(by0 - origin[1])))
    return layer


# ---------- the face ----------
FEMALE_HEAD = "M120,52 C160,52 180,84 180,124 C180,166 152,194 120,194 C88,194 60,166 60,124 C60,84 80,52 120,52 Z"
MALE_HEAD = "M120,50 C162,50 182,82 182,122 C182,162 166,192 120,196 C74,192 58,162 58,122 C58,82 78,50 120,50 Z"
BALD_HEAD = "M120,40 C164,40 184,76 182,120 C182,160 166,190 120,194 C74,190 58,160 58,120 C56,76 76,40 120,40 Z"
SHOULDERS = "M28,280 C32,236 70,212 120,212 C170,212 208,236 212,280 Z"


def hair_gradient(h):
    base, hl, dark = h
    return Linear(0, 0, 1, 1, [(0, mix(hl, base, 0.2)), (0.5, base), (1, dark)])


def hair_back(p, a, h):
    """The hair behind the head and shoulders, drawn first."""
    gender, length = a["gender"], a["hair_length"]
    if gender == "f" and length == "short":
        p.fill(path("M50,118 C44,58 84,32 120,32 C156,32 196,58 190,118 L194,186 Q172,202 150,190 L90,190 "
                    "Q68,202 46,186 Z"), hair_gradient(h))
    elif gender == "f" and length == "medium":
        p.fill(path("M48,118 C42,56 84,32 120,32 C156,32 198,56 192,118 L196,224 Q172,236 152,222 L88,222 "
                    "Q68,236 44,224 Z"), hair_gradient(h))
    elif gender == "f":
        p.fill(path("M48,118 C42,56 84,32 120,32 C156,32 198,56 192,118 L198,254 Q172,266 152,248 L88,248 "
                    "Q68,266 42,254 Z"), hair_gradient(h))
    elif length == "long":
        p.fill(path("M50,118 C46,58 84,34 120,34 C156,34 194,58 190,118 L192,214 Q172,224 156,212 L84,212 "
                    "Q68,224 48,214 Z"), hair_gradient(h))


def body(p, a, skin):
    _, base, shade, _, _ = skin
    o, od, ol = OUTFITS[a["outfit"]]
    p.fill(path(SHOULDERS), Linear(0, 0, 1, 0, [(0, ol), (0.55, o), (1, od)]))
    neck = mix(base, shade, 0.35)
    if a["gender"] == "f":  # scoop neck
        p.fill(path("M98,212 Q120,246 142,212 Z"), neck)
        p.stroke(path("M97,213 Q120,248 143,213"), od, 2.5, 0.8)
    else:  # crew neck
        p.stroke(path("M94,211 Q120,228 146,211"), od, 8)
    x, w = (102, 36) if a["gender"] == "f" else (100, 40)
    p.fill(rounded_rect(x, 168, w, 48, 10), neck)
    p.fill(ellipse(120, 191, 23, 9), shade)


def head(p, a, skin):
    _, base, shade, _, blush = skin
    male = a["gender"] == "m"
    bald = a["hair_length"] == "bald"
    rx, ry, ex = (10, 15, 60) if male else (9, 14, 62)
    p.fill(ellipse(ex, 132, rx, ry), mix(base, shade, 0.3))
    p.fill(ellipse(240 - ex, 132, rx, ry), shade)
    outline = BALD_HEAD if bald else MALE_HEAD if male else FEMALE_HEAD
    p.fill(path(outline), Radial(0.42, 0.34, 0.72, [(0, mix(base, WHITE, 0.3)), (0.55, base), (1, shade)]))
    if bald:  # a shaved head shines
        p.fill(ellipse(100, 62, 20, 10, rotate=-18), WHITE, 0.55)
        p.fill(ellipse(124, 53, 5, 3), WHITE, 0.45)
    if a["skin"] in HIGHLIGHTS:  # forehead and cheekbones
        hl = HIGHLIGHTS[a["skin"]]
        p.fill(ellipse(106, 96, 16, 6), hl, 0.5)
        p.fill(ellipse(80, 154, 8, 4), hl, 0.5)
        p.fill(ellipse(160, 154, 8, 4), hl, 0.35)
    else:
        p.fill(ellipse(86, 157, 11, 6), blush, 0.32)
        p.fill(ellipse(154, 157, 11, 6), blush, 0.32)


def beard(p, a, main, light):
    """A full beard round the jaw, drawn before the eyes and the mouth, which sit on top of it."""
    dark = mix(main, OUTLINE, 0.3)
    p.fill(path("M62,120 C60,176 84,214 120,216 C156,214 180,176 178,120 L170,122 C168,148 156,160 140,160 "
                "C130,160 125,166 120,166 C115,166 110,160 100,160 C84,160 72,148 70,122 Z"),
           Linear(0, 0, 0, 1, [(0, mix(main, light, 0.4)), (1, dark)]))
    for d in ("M80,178 Q84,186 82,192", "M100,192 Q102,200 100,206", "M140,192 Q138,200 140,206",
              "M160,178 Q156,186 158,192", "M120,198 L120,210"):
        p.stroke(path(d), dark, 2, 0.7)


def eyes(p, a):
    iris = eye_colour(a)
    for cx in (97, 143):
        p.fill(ellipse(cx, 130, 13.5, 16), WHITE)
        ix = cx + 1 if cx < 120 else cx - 1
        p.fill(ellipse(ix, 133, 9.5, 9.5), iris)
        p.fill(ellipse(ix, 133, 5.2, 5.2), mix(iris, "#0b0a0c", 0.85))
        p.fill(ellipse(ix + 4, 128.5, 3.1, 3.1), WHITE)
        p.fill(ellipse(ix - 3, 137, 1.4, 1.4), WHITE)
    p.stroke(path("M83,126 Q97,109 111,124"), OUTLINE, 3.1)
    p.stroke(path("M129,124 Q143,109 157,126"), OUTLINE, 3.1)
    if a["gender"] == "f":  # a lash flick at the outer corners
        p.stroke(path("M83,126 L77,121"), OUTLINE, 2.5)
        p.stroke(path("M157,126 L163,121"), OUTLINE, 2.5)


def brows(p, a, colour):
    lift = -3 if a["glasses"] != "none" else 0  # above the frames
    width = 5.5 if a["gender"] == "m" else 4
    p.stroke(path(f"M83,{104 + lift} Q97,{97 + lift} 111,{103 + lift}"), colour, width)
    p.stroke(path(f"M129,{103 + lift} Q143,{97 + lift} 157,{104 + lift}"), colour, width)


def nose(p, a, skin):
    _, base, shade, _, _ = skin
    if a["gender"] == "m":
        p.stroke(path("M112,148 Q108,158 114,160 Q120,163 126,160 Q132,158 128,148"), shade, 3)
        p.fill(ellipse(119, 146, 2.2, 2.2), mix(base, WHITE, 0.3))
    else:
        p.stroke(path("M115,151 Q120,158 125,151"), shade, 3)
        p.fill(ellipse(118, 148, 2, 2), mix(base, WHITE, 0.4))


def mouth(p, a, skin):
    lip = skin[3]
    dy = 8 if a["facial_hair"] in WITH_MUSTACHE else 1 if a["gender"] == "m" else 0
    p.fill(path(f"M105,{168 + dy} Q120,{184 + dy} 135,{168 + dy} Q120,{174 + dy} 105,{168 + dy} Z"),
           mix(lip, OUTLINE, 0.25))
    p.stroke(path(f"M110,{171 + dy} Q120,{175 + dy} 130,{171 + dy}"), WHITE, 2)


def facial_hair_front(p, a, main, light):
    """The mustache and goatee, drawn over the mouth's corners."""
    kind = a["facial_hair"]
    if kind in ("goatee", "goatee mustache"):
        top = 186 if kind == "goatee mustache" else 182
        p.fill(path(f"M108,{top} Q120,{top - 3} 132,{top} Q131,{top + 12} 120,{top + 16} Q109,{top + 12} 108,{top} Z"),
               main)
        p.stroke(path(f"M114,{top + 7} Q120,{top + 10} 126,{top + 7}"), light, 2, 0.7)
    if kind == "goatee mustache":  # joined round the corners of the mouth
        p.stroke(path("M99,167 Q101,182 110,190"), main, 5.5)
        p.stroke(path("M141,167 Q139,182 130,190"), main, 5.5)
    if kind in WITH_MUSTACHE:
        p.fill(path("M96,166 C102,154 116,155 120,160 C124,155 138,154 144,166 C136,172 126,169 120,166 "
                    "C114,169 104,172 96,166 Z"), mix(main, OUTLINE, 0.1))
        p.stroke(path("M104,162 Q112,158 118,162"), light, 2, 0.8)


def glasses(p, a):
    """Frames over the eyes, the arms running back to the ears. Red frames are rounded rectangles, blue and silver
    ones round; a lens is a faint white tint with one glint."""
    colour = frame_colour(a["glasses"], a["skin"])
    if a["glasses"] == "red":
        for x in (76, 122):
            lens = rounded_rect(x, 114, 42, 32, 12)
            p.fill(lens, WHITE, 0.12)
            p.stroke(lens + lens[:1], colour, 5)
        p.stroke([(118, 124), (122, 124)], colour, 5)
    else:
        for cx in (97, 143):
            lens = ellipse(cx, 130, 20, 20)
            p.fill(lens, WHITE, 0.12)
            p.stroke(lens + lens[:1], colour, 4.5 if a["glasses"] == "silver" else 5)
        p.stroke(path("M117,127 Q120,122 123,127"), colour, 5)
    p.stroke([(77, 124), (62, 120)], colour, 5)
    p.stroke([(163, 124), (178, 120)], colour, 5)
    for x in (84, 130):
        p.stroke(path(f"M{x},121 Q{x + 3},115 {x + 9},114"), WHITE, 2.5, 0.8)


def curls(p, h):
    """Medium hair on a man: a crown of curls."""
    base, hl, _ = h
    for cx, cy, r in ((70, 92, 20), (84, 68, 22), (108, 54, 24), (134, 52, 24), (158, 64, 22), (172, 88, 20),
                      (64, 114, 12), (177, 112, 12), (96, 80, 16), (146, 80, 16), (120, 76, 16)):
        p.fill(ellipse(cx, cy, r, r), base)
    for cx, cy, r in ((80, 62, 5), (104, 46, 6), (130, 44, 5), (66, 86, 4), (96, 74, 4), (158, 58, 4)):
        p.fill(ellipse(cx, cy, r, r), mix(hl, base, 0.3))


def curtain(p, h, end):
    """A centre-parted fringe with a lock down each side to the given row."""
    base, hl, dark = h
    p.fill(path("M58,120 C56,64 86,42 120,44 C154,42 184,64 182,120 C174,92 152,74 122,70 C90,74 68,94 58,120 Z"),
           hair_gradient(h))
    p.stroke([(120, 46), (122, 70)], dark, 2.5)
    p.fill(path(f"M58,104 C48,160 50,{end - 40} 58,{end} L82,{end - 4} C72,{end - 44} 68,160 74,110 Z"), base)
    p.fill(mirror(path(f"M58,104 C48,160 50,{end - 40} 58,{end} L82,{end - 4} C72,{end - 44} 68,160 74,110 Z")),
           mix(base, dark, 0.45))
    p.stroke(path(f"M66,140 C62,170 63,{end - 50} 68,{end - 24}"), mix(hl, base, 0.2), 3, 0.8)
    p.stroke(path("M92,52 C106,46 124,46 138,50"), mix(hl, WHITE, 0.15), 4, 0.8)


def hair_front(p, a, h):
    """The fringe and the strands in front of the face, drawn after it."""
    base, hl, dark = h
    gender, length = a["gender"], a["hair_length"]
    if length == "bald":
        return
    if gender == "m" and length == "short":
        p.fill(path("M60,120 C56,70 84,38 120,38 C158,38 186,66 180,120 L176,120 C174,104 168,94 158,88 "
                    "C140,80 104,78 84,90 C72,98 66,108 64,120 Z"), hair_gradient(h))
        p.fill(path("M59,116 L66,116 L66,134 L60,132 Z"), base)
        p.fill(path("M181,116 L174,116 L174,134 L180,132 Z"), mix(base, dark, 0.45))
        p.stroke(path("M92,54 C106,46 126,46 142,52"), mix(hl, WHITE, 0.15), 4, 0.8)
    elif gender == "m" and length == "medium":
        curls(p, h)
    elif gender == "m":
        curtain(p, h, 214)
    elif length == "short":
        p.fill(path("M58,116 C56,62 88,40 124,40 C160,40 186,66 182,116 C172,92 150,80 128,82 C108,84 90,98 66,108 Z"),
               hair_gradient(h))
        p.fill(path("M58,100 C52,140 54,168 60,190 L80,188 C70,160 70,130 76,104 Z"), base)
        p.fill(path("M183,88 C189,136 186,168 180,190 L162,188 C170,160 172,124 164,100 Z"), mix(base, dark, 0.45))
        p.stroke(path("M88,58 C104,48 128,46 146,54"), mix(hl, WHITE, 0.15), 4, 0.8)
    else:
        curtain(p, h, 226 if length == "medium" else 254)


def draw(a):
    """The avatar as a Painter holding the finished picture and the operations that made it."""
    p = Painter()
    skin, h = SKINS[a["skin"]], HAIRS[a["hair_color"]]
    if a["skin"] == "darker" and a["hair_color"] == "brown":  # close to the skin in tone: deepen it so the two stay apart
        h = (mix(h[0], h[2], 0.45), h[0], mix(h[2], OUTLINE, 0.3))
    main, light = facial_tones(a["hair_color"], a["skin"])
    hair_back(p, a, h)
    body(p, a, skin)
    head(p, a, skin)
    if a["facial_hair"] == "beard":
        beard(p, a, main, light)
    eyes(p, a)
    brows(p, a, main)
    nose(p, a, skin)
    mouth(p, a, skin)
    facial_hair_front(p, a, main, light)
    if a["glasses"] != "none":
        glasses(p, a)
    hair_front(p, a, h)
    return p


# ---------- the set ----------
def allocate(n, weights, rng):
    """Exact counts for the weights (largest remainder), then shuffled."""
    raw = [n * w for _, w in weights]
    counts = [int(r) for r in raw]
    for i in sorted(range(len(raw)), key=lambda i: raw[i] - counts[i], reverse=True)[: n - sum(counts)]:
        counts[i] += 1
    pool = [v for (v, _), k in zip(weights, counts) for _ in range(k)]
    rng.shuffle(pool)
    return pool


def clash_count(a):
    """How many colours fight red hair: red frames and a red top count one each."""
    if a["hair_color"] != "red" or a["hair_length"] == "bald":
        return 0
    return (a["glasses"] == "red") + (a["outfit"] == "red")


def clashes(a):
    """True when colours fight: red hair with red frames or a red top."""
    return clash_count(a) > 0


# What a swap may change without breaking coverage: never hair colour, hair length or whether there are glasses.
SWAP_KEYS = ("outfit", "frame", "facial_hair")


def swap(a, b, key):
    """Swap one free attribute between two avatars of the same gender and skin. "frame" swaps frame colours
    between two glasses wearers, so who wears glasses never changes."""
    if key == "frame":
        if a["glasses"] == "none" or b["glasses"] == "none":
            return False
        key = "glasses"
    if a[key] == b[key]:
        return False
    a[key], b[key] = b[key], a[key]
    return True


def repair(avatars):
    """Swap outfits or frame colours within a gender and skin until nothing clashes.

    Swaps keep every count and every covered look exact. The scan order is fixed, so the result is deterministic.
    """
    for a in avatars:
        for key in ("outfit", "frame"):
            if not clashes(a):
                break
            for b in avatars:
                if b is a or (b["gender"], b["skin"]) != (a["gender"], a["skin"]):
                    continue
                before = clash_count(a) + clash_count(b)
                if not swap(a, b, key):
                    continue
                if clash_count(a) + clash_count(b) < before and not clashes(b):  # red frames and a red top take a swap each
                    break
                swap(a, b, key)
    left = [a for a in avatars if clashes(a)]
    if left:
        raise ValueError(f"{len(left)} avatar(s) still clash; adjust the counts or the rules")


# Everything the tags say, so everything a screen reader announces. Gender is left out on purpose: it is never
# announced, so a man and a woman alike in everything else would share an accessible name.
LOOK = ("skin", "hair_color", "hair_length", "glasses", "facial_hair", "outfit")


def look(a):
    """What the accessible name says: no two avatars may share it (BundledAvatarLibraryTests).

    A bald avatar's hair colour is not tagged, so it is left out of the look as well.
    """
    return tuple(None if k == "hair_color" and a["hair_length"] == "bald" else a[k] for k in LOOK)


def make_distinct(avatars):
    """Swap outfits, frame colours or facial hair (within a gender and skin) until no two avatars look the same.

    The free attributes are dealt independently of the covered looks, so two avatars can come out alike, a man
    and a woman included, since the look leaves gender out. A swap keeps every count and every covered look
    exact and is taken only when it leaves both avatars unique and clash-free. The scan order is fixed, so the
    result is deterministic.
    """
    seen = collections.Counter(look(a) for a in avatars)
    for a in avatars:
        for key in SWAP_KEYS:
            if seen[look(a)] == 1:
                break
            for b in avatars:
                if b is a or (b["gender"], b["skin"]) != (a["gender"], a["skin"]):
                    continue
                before = (look(a), look(b))
                if not swap(a, b, key):
                    continue
                after = (look(a), look(b))
                if not clashes(a) and not clashes(b) and all(seen[s] == 0 for s in after):
                    for s in before:
                        seen[s] -= 1
                    for s in after:
                        seen[s] += 1
                    break
                swap(a, b, key)
    left = sum(n - 1 for n in seen.values() if n > 1)
    if left:
        raise ValueError(f"{left} avatar(s) still look like another; adjust the counts or the rules")


def covered_looks(gender, skin):
    """The looks every gender x skin group must hold at least once: each hair colour the skin allows (a non-zero
    weight in HAIR_COLOR_COUNTS) in each hair length, with and without glasses, and for men a bald head with and
    without glasses. So any hair colour, hair length and glasses filter a person combines finds a face."""
    colours = [colour for colour, weight in HAIR_COLOR_COUNTS[skin].items() if weight > 0]
    looks = [(colour, length, glasses) for colour in colours for length in COVERED_LENGTHS for glasses in (True, False)]
    if gender == "m":
        looks += [(None, "bald", True), (None, "bald", False)]
    return looks


def build_group(gender, skin, rng):
    """The PER_GROUP avatars of one gender and skin: every covered look, then the rest dealt by the weights."""
    looks = covered_looks(gender, skin)
    rest = PER_GROUP - len(looks)
    if rest < 0:
        raise ValueError(f"{gender}/{skin} needs {len(looks)} covered looks but holds only {PER_GROUP}")
    weights = HAIR_COLOR_COUNTS[skin]
    colour_weights = [(colour, weight / sum(weights.values())) for colour, weight in weights.items() if weight > 0]
    wears = 1 - dict(GLASSES_RATIOS)["none"]
    looks += zip(allocate(rest, colour_weights, rng), allocate(rest, HAIR_LENGTH_RATIOS[gender], rng),
                 allocate(rest, [(True, wears), (False, 1 - wears)], rng))
    bald_colours = iter(allocate(sum(1 for _, length, _ in looks if length == "bald"), colour_weights, rng))
    frames = iter(allocate(sum(1 for *_, glasses in looks if glasses), [(f, 1 / len(FRAMES)) for f in FRAMES], rng))
    outfits = allocate(PER_GROUP, [(o, 1 / len(OUTFITS)) for o in OUTFITS], rng)
    facial = allocate(PER_GROUP, FACIAL_HAIR_RATIOS, rng) if gender == "m" else ["none"] * PER_GROUP
    group = []
    for (colour, length, glasses), outfit, beard_kind in zip(looks, outfits, facial):
        group.append({"gender": gender, "skin": skin, "hair_length": length, "outfit": outfit, "facial_hair": beard_kind,
                      "hair_color": next(bald_colours) if length == "bald" else colour,
                      "glasses": next(frames) if glasses else "none"})
    rng.shuffle(group)  # so a file's number says nothing about whether it was a covered look
    return group


def build_set():
    rng = random.Random(SEED)
    avatars = [a for gender in ("m", "f") for skin in SKINS for a in build_group(gender, skin, rng)]
    repair(avatars)
    make_distinct(avatars)
    numbers = collections.Counter()
    for a in avatars:
        tone = SKINS[a["skin"]][0]
        numbers[(tone, a["gender"])] += 1
        # The "pixel-avatar_" prefix is kept from the first, pixel-art library: the hiring pool and the Seeder name these files.
        a["file"] = f"pixel-avatar_{tone}_{a['gender']}_{numbers[(tone, a['gender'])]:02d}.png"
    return avatars


def record(i, a):
    tone = SKINS[a["skin"]][0]
    word = "man" if a["gender"] == "m" else "woman"
    has_glasses = a["glasses"] != "none"
    bald = a["hair_length"] == "bald"
    tags = [
        f"skin-{tone}",  # no gender tag: gender_presentation is data for drawing a fitting name, never a filter
        # A bald head has no hair to colour: a hair colour chip must not find it (its brows and beard keep the colour).
        *(["bald"] if bald else [f"{a['hair_length']} hair", f"{a['hair_color']} hair"]),
        f"{a['outfit']} top",
        "glasses" if has_glasses else "no-glasses",
    ]
    if has_glasses:
        tags.append(f"{a['glasses']} glasses")
    # One tag per feature, so the mustache chip finds every face with one, whatever else it has.
    tags += {"none": [], "mustache": ["mustache"], "beard": ["beard", "mustache"], "goatee": ["goatee"],
             "goatee mustache": ["goatee", "mustache"]}[a["facial_hair"]]
    return {
        "id": i,
        "file": a["file"],
        "skin_tone": tone,
        "gender_presentation": word,
        "hair": "bald" if bald else f"{a['hair_length']} {a['hair_color']}",
        "hair_length": a["hair_length"],
        "hair_color": a["hair_color"],
        "glasses": has_glasses,
        "glasses_color": a["glasses"] if has_glasses else None,
        "facial_hair": a["facial_hair"],
        "outfit":f"{a['outfit']} top",
        "outfit_color": a["outfit"],
        "tags": tags,
    }


def master(avatars):
    records = [record(i + 1, a) for i, a in enumerate(avatars)]

    def counts(key):
        return dict(sorted(collections.Counter(str(r[key]).lower() for r in records).items()))

    return {
        "description": "Master index of the bundled avatars. One record per PNG in this folder.",
        "generated": GENERATED,
        "generator": "tools/avatar-pixel-art/generate.py",
        "count": len(records),
        "notes": [
            "Generated; do not edit by hand. Change tools/avatar-pixel-art/generate.py and rerun it.",
            "skin_tone uses fair, tan and dark, the words the picker's Light / Tan / Dark buttons map; the art calls them fair, olive and darker.",
            "Backgrounds are transparent, so there is no background_color.",
            "gender_presentation is never shown or filtered on; the app reads it only to give a drawn picture a name that fits (Agents/NameGenders.json).",
        ],
        "vocab_counts": {k: counts(k) for k in ("skin_tone", "gender_presentation", "hair_length", "hair_color", "glasses_color", "facial_hair", "outfit_color")},
        "distinct_tags": sorted({t for r in records for t in r["tags"] if not t.startswith("skin-")}),
        "avatars": records,
    }


# ---------- output ----------
def write_text(path_, text):
    path_.write_text(text, encoding="utf-8", newline="\r\n")  # the repository keeps text files CRLF


def to_svg(painter, title):
    """The avatar as an SVG built from the same operations, with every curve already flattened to points."""
    parts = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{" ".join(str(v) for v in VIEW)}" '
             f'width="{PNG_SIDE}" height="{PNG_SIDE}" role="img" aria-label="{title}">', f"<title>{title}</title>"]
    defs, body_ = [], []
    for op in painter.ops:
        pts = " ".join(f"{x:.1f},{y:.1f}" for x, y in op[1])
        if op[0] == "fill":
            _, _, paint, opacity = op
            if isinstance(paint, str):
                fill = paint
            else:
                gid = f"g{len(defs)}"
                defs.append(paint.svg(gid))
                fill = f"url(#{gid})"
            body_.append(f'<polygon points="{pts}" fill="{fill}" fill-opacity="{opacity:g}"/>')
        else:
            _, _, colour, opacity, width = op
            body_.append(f'<polyline points="{pts}" fill="none" stroke="{colour}" stroke-opacity="{opacity:g}" '
                         f'stroke-width="{width:g}" stroke-linecap="round" stroke-linejoin="round"/>')
    return "\n".join(parts + ["<defs>" + "".join(defs) + "</defs>"] + body_ + ["</svg>"]) + "\n"


def contact_sheet(images, path_, cell=128, cols=14, gap=8):
    rows = (len(images) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * (cell + gap) + gap, rows * (cell + gap) + gap), (236, 236, 240, 255))
    for i, img in enumerate(images):
        ox, oy = gap + (i % cols) * (cell + gap), gap + (i // cols) * (cell + gap)
        tile = Image.new("RGBA", (cell, cell), (250, 250, 252, 255))
        tile.alpha_composite(img.convert("RGBA").resize((cell, cell), Image.Resampling.LANCZOS))
        sheet.paste(tile, (ox, oy))
    sheet.save(path_)


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT, help="library folder for the PNGs and master.json (default: the bundled library)")
    parser.add_argument("--svg-dir", type=Path, help="also write each avatar as an SVG here")
    parser.add_argument("--sheet", type=Path, help="also write a contact sheet PNG of every avatar here")
    args = parser.parse_args()

    avatars = build_set()
    args.out.mkdir(parents=True, exist_ok=True)
    if args.svg_dir:
        args.svg_dir.mkdir(parents=True, exist_ok=True)
    records = master(avatars)["avatars"]
    images = []
    for a, r in zip(avatars, records):
        painter = draw(a)
        image = painter.png()
        image.save(args.out / a["file"], optimize=True)
        images.append(image)
        if args.svg_dir:
            beard_text = "" if r["facial_hair"] == "none" else f", {r['facial_hair']}"
            hair = "bald" if r["hair"] == "bald" else f"{r['hair']} hair"
            title = f"{r['skin_tone']} {r['gender_presentation']}, {hair}{beard_text}, {r['outfit']}"
            write_text(args.svg_dir / (Path(a["file"]).stem + ".svg"), to_svg(painter, title))
    write_text(args.out / "master.json", json.dumps(master(avatars), indent=1, ensure_ascii=False) + "\n")
    if args.sheet:
        contact_sheet(images, args.sheet)

    wanted = {a["file"] for a in avatars}
    stale = sorted(p.name for p in args.out.glob("*.png") if p.name not in wanted)
    print(f"Wrote {len(avatars)} avatars and master.json to {args.out}")
    if stale:
        print(f"{len(stale)} PNG(s) in that folder are not in master.json; delete them: {', '.join(stale[:5])}{' ...' if len(stale) > 5 else ''}")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
