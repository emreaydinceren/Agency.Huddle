"""Generate the bundled Avatar Library: 252 pixel-art avatars, their PNGs and master.json.

Each gender x skin group holds 42 avatars (PER_GROUP), six in each outfit colour. A group first
holds every covered look (covered_looks()): each hair colour the skin allows, in each hair length,
with and without glasses, and for men a bald head with and without. The rest are dealt by the
hair colour weights (HAIR_COLOR_COUNTS) and the length, glasses and facial hair ratios. Every
allocation uses exact counts and a seeded shuffle, so the same script always produces the same
files. Last passes swap outfits, frame colours or facial hair to remove colour clashes and
duplicate accessible names, never touching a covered look.

Usage (from the repository root):

    python tools/avatar-pixel-art/generate.py
    python tools/avatar-pixel-art/generate.py --svg-dir <folder> --sheet <file.png>

See README.md beside this file.
"""
import argparse
import collections
import json
import random
import sys
from pathlib import Path

from PIL import Image

GRID = 32                 # the art is drawn on a 32 x 32 grid
PNG_SIDE = 256            # BundledAvatarLibraryTests pins 256 x 256
SEED = 20261111           # changing it reshuffles hair, glasses and facial hair
GENERATED = "2026-11-21"  # written into master.json; bump it when the art changes
OUTLINE = "#2a1f2d"
EYE = "#1d1626"
LENS = "#eef5fb"
GLASS_TINT = "#b9d3ec"  # a cool tint for lenses on skin too bright to lighten (glasses())

REPO = Path(__file__).resolve().parents[2]
DEFAULT_OUT = REPO / "src" / "Huddle.App" / "AvatarLibrary"

# name -> (skin_tone written to master.json, base, shade, mouth, blush). The blush is no longer drawn; it is kept
# so the tuple keeps its shape.
# skin_tone uses the words SkinGroups.cs already maps to the picker's Light / Tan / Dark buttons.
SKINS = {
    "fair": ("fair", "#f8d9c4", "#e6b79b", "#b8484f", "#f2a3a3"),
    "olive": ("tan", "#c99a6b", "#a97c50", "#9a3f3f", "#d98f7a"),
    # Warm and mid-dark, as measured off photos of dark-skinned faces in even light, with a lip darker than the skin.
    # The first tone (#7f4f32) was darker than those faces' shadows, so eyes, brows and beards sank into it.
    "darker": ("dark", "#a0684a", "#7d4c35", "#6e3530", "#9a5640"),
}
# Light on the forehead, the bridge of the nose and the cheekbones, which gives a dark face its shape; fair and
# olive faces read from their dark features alone.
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
FRAMES = {"red": "#c0392b", "blue": "#2f6fd0", "silver": "#a9b4c2"}  # no black: it fused with dark hair and the outline
# A frame must stand off the skin in brightness, not only in hue: silver on tan and red on darker skin were
# near-equal luma and read as a smudge or a mask. Silver also stays a mid or dark grey on every skin: a light
# grey beside the pupil reads as the white of the eye, so tan takes gunmetal and darker takes steel.
FRAME_OVERRIDES = {("silver", "fair"): "#8f9bab", ("silver", "olive"): "#6f7b8c", ("silver", "darker"): "#8f9bab",
                   ("red", "darker"): "#e0524a"}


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
WITH_MUSTACHE = {"mustache", "beard", "goatee mustache"}  # each draws the mustache row and moves the lip down

HEAD = {9: (12, 19), **{y: (11, 20) for y in range(10, 18)}, 18: (12, 19), 19: (13, 18), 20: (14, 17)}
# A square jaw: full width one row lower and a chin two pixels wider than the neck, so the outline steps in
# under it. Without the step a mustache, which moves the lip to row 19, leaves a chin as narrow as the neck.
MALE_HEAD = {**HEAD, 19: (12, 19), 20: (13, 18)}
# A mustache sits on row 18 and the lip on row 19, right where MALE_HEAD starts to narrow, so the jaw read as
# a point under the lip. This one keeps full width through the mustache row and stays square to the chin.
MUSTACHE_HEAD = {**HEAD, 18: (11, 20), 19: (12, 19), 20: (12, 19)}
BALD_CROWN = {6: (13, 18), 7: (12, 19), 8: (11, 20), 9: (11, 20)}  # the top of a bald head, inside the hair's outline
TORSO = {23: (9, 22), 24: (7, 24), **{y: (5, 26) for y in range(25, 32)}}


class Canvas:
    """A sparse pixel map painted in layers: later calls overwrite earlier ones."""

    def __init__(self):
        self.px = {}

    def rect(self, x, y, w, h, c):
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                self.px[(xx, yy)] = c

    def row(self, y, x0, x1, c):
        self.rect(x0, y, x1 - x0 + 1, 1, c)

    def dots(self, pts, c):
        for p in pts:
            self.px[p] = c

    def shape(self, rows, c):
        for y, spans in rows.items():
            for x0, x1 in spans if isinstance(spans, list) else [spans]:
                self.row(y, x0, x1, c)


# ---------- drawing ----------
def hair_back(c, gender, length, h):
    """The hair behind the head and shoulders, drawn first."""
    _, _, dark = h
    if gender == "f" and length == "long":
        c.rect(9, 10, 14, 18, dark)
        c.shape({28: [(9, 11), (20, 22)], 29: [(10, 11), (20, 21)]}, dark)
    elif gender == "f" and length == "medium":
        c.rect(9, 10, 14, 14, dark)
    elif gender == "f":
        c.rect(9, 10, 14, 10, dark)
    elif length == "long":
        c.rect(9, 10, 14, 13, dark)


def hair_front(c, gender, length, h):
    """The fringe and the strands in front of the face, drawn after it."""
    base, hl, dark = h
    if length == "bald":  # shaved: no hair on the head at all; the crown is skin (head())
        return
    if gender == "m":
        c.shape({6: (13, 18), 7: (11, 20), 8: (10, 21), 9: (10, 21), 10: [(10, 14), (17, 21)], 11: [(10, 11), (20, 21)]}, base)
        c.dots([(14, 7), (15, 7), (12, 8), (13, 9), (18, 8)], hl)
        if length != "medium":
            c.dots([(15, 10), (16, 10), (15, 11)], base)
        if length == "short":
            c.rect(10, 12, 1, 2, base)
            c.rect(21, 12, 1, 2, base)
        elif length == "medium":  # a centre part, then uneven locks over the ears that stop at the jaw
            c.shape({11: [(10, 12), (19, 21)], 12: [(10, 11), (20, 21)]}, base)
            c.rect(10, 13, 1, 5, base)
            c.rect(21, 13, 1, 4, base)
            c.dots([(10, 12), (21, 11), (10, 15)], hl)
            c.dots([(10, 18), (11, 18), (21, 17)], dark)
        else:
            c.rect(9, 11, 2, 11, base)
            c.rect(21, 11, 2, 11, base)
            c.dots([(9, 22), (22, 22)], base)
            c.dots([(10, 13), (10, 16), (21, 14), (21, 18)], hl)
            c.dots([(9, 12), (22, 12)], dark)
    else:
        c.shape({6: (13, 18), 7: (11, 20), 8: (10, 21), 9: (10, 21), 10: [(10, 17), (20, 21)], 11: [(10, 15), (20, 21)], 12: [(10, 12)]}, base)
        c.dots([(13, 7), (14, 7), (12, 8), (15, 9), (16, 9), (11, 10)], hl)
        if length == "short":
            c.rect(9, 11, 3, 8, base)
            c.rect(20, 11, 3, 8, base)
            c.row(19, 9, 11, dark)
            c.row(19, 20, 22, dark)
            c.dots([(10, 13), (10, 15), (21, 14)], hl)
        elif length == "medium":  # to the shoulders
            c.rect(9, 11, 3, 13, base)
            c.rect(20, 11, 3, 13, base)
            c.row(24, 10, 11, dark)  # the tips turn in on the shoulders
            c.row(24, 20, 21, dark)
            c.dots([(10, 13), (10, 18), (21, 14), (21, 20)], hl)
        else:
            c.rect(9, 11, 3, 16, base)
            c.rect(20, 11, 3, 16, base)
            c.shape({27: [(9, 11), (20, 22)], 28: [(10, 11), (20, 21)]}, base)
            c.dots([(10, 13), (10, 17), (10, 22), (21, 14), (21, 19), (21, 24)], hl)
            c.dots([(11, 25), (20, 26)], dark)


def body(c, skin, outfit, gender):
    _, s, sh, _, _ = skin
    o, od, ol = outfit
    c.shape(TORSO, o)
    c.rect(5, 27, 2, 5, od)
    c.rect(25, 27, 2, 5, od)
    c.rect(14, 19, 4, 5, sh)
    if gender == "f":  # scoop neck
        c.shape({23: (13, 18), 24: (14, 17)}, s)
        c.row(23, 14, 17, sh)
        c.row(25, 14, 17, od)
        c.dots([(13, 24), (18, 24)], od)
    else:  # crew neck
        c.row(23, 13, 18, od)
        c.row(24, 13, 18, od)
        c.row(23, 14, 17, sh)
    c.dots([(9, 24), (22, 24), (8, 25), (23, 25)], ol)


def head(c, skin_name, gender, facial, length):
    skin = SKINS[skin_name]
    _, s, sh, mouth, _ = skin
    shape, jaw_shade = HEAD, [(19, 18), (18, 19), (17, 20)]
    if facial in ("mustache", "goatee mustache"):
        shape, jaw_shade = MUSTACHE_HEAD, [(20, 18), (19, 19), (19, 20)]
    elif gender == "m":
        shape, jaw_shade = MALE_HEAD, [(19, 18), (19, 19), (18, 20)]
    c.shape(shape, s)
    if length == "bald":  # the crown, where the hair would be, with a shine on the left and shade on the right
        c.shape(BALD_CROWN, s)
        c.dots([(13, 7), (14, 7), (12, 8)], mix(s, "#ffffff", 0.35))
        c.dots([(18, 7), (19, 8), (20, 9)], sh)
    c.dots([(10, 13), (10, 14), (10, 15), (21, 13), (21, 14), (21, 15)], s)
    c.dots([(21, 14)], sh)
    c.rect(20, 10, 1, 8, sh)
    c.dots(jaw_shade, sh)  # follows the right edge of the jaw
    c.rect(13, 14, 1, 2, EYE)
    c.rect(18, 14, 1, 2, EYE)
    c.dots([(16, 16), (16, 17)], sh)
    c.row(18, 15, 16, mouth)
    if skin_name in HIGHLIGHTS:  # forehead, the bridge of the nose, cheekbones; hair, beard and glasses paint over it
        c.dots([(14, 11), (15, 11), (16, 11), (15, 16), (12, 16), (19, 16)], HIGHLIGHTS[skin_name])
    if gender == "f":  # the lash pixel; no blush, which was the most stereotyped cue and barely showed on darker skin
        c.dots([(12, 14), (19, 14)], EYE)


def luma(col):
    """Perceived brightness of a '#rrggbb' colour, 0 to 255."""
    return 0.299 * int(col[1:3], 16) + 0.587 * int(col[3:5], 16) + 0.114 * int(col[5:7], 16)


BEARD_EDGE = 0.35  # how far a blonde beard's edge leans from the hair's dark tone towards OUTLINE


def facial_tones(skin_name, skin, hair_name, h):
    """(main, light) for facial hair: the hair colour, stepped darker until it stands off the skin.

    Black never goes past its own base: anything darker is darker than the outline, and hair, beard
    and outline fuse into one mass. Blonde is a shade darker than the hair on every skin, textured with
    the hair's own base: stepping it until it stood off the skin left it far darker than the hair (a
    muddy olive on tan), so a blonde beard is set off by an edge instead (facial_hair). Otherwise the
    light tone leans towards the skin, so the texture stays as strong as the contrast allows.
    """
    base, _, dark = h
    if hair_name == "blonde":
        return mix(base, dark, 0.5), base
    if hair_name == "black":
        main = base
    else:
        for main in (base, dark, mix(dark, OUTLINE, 0.5)):
            if abs(luma(main) - luma(skin[1])) >= 70:
                break
    return main, mix(main, skin[1], 0.45 if hair_name == "black" else 0.3)


def facial_hair(c, kind, skin_name, hair_name):
    """A mustache, a full beard with one, a goatee, or a goatee joined to a mustache, in tones that stand off the skin.

    The full beard starts at the sideburns, runs down the jaw and rounds off under the chin onto the
    neck, so it reads as part of the hair rather than a patch on the chin. A goatee covers the chin
    under the lip and tapers onto the neck. Every kind with a mustache (WITH_MUSTACHE) sits on the
    mouth row and moves the lip one row down. That leaves a row of skin under the nose, so the hair
    never touches the bottom rim of the glasses, and the lip shows below the mustache instead of inside
    it; a goatee mustache wraps the corners of that lip down to the goatee. Drawn after the hairline
    pass, so it keeps its own shading.
    """
    if kind == "none":
        return
    skin = SKINS[skin_name]
    main, light = facial_tones(skin_name, skin, hair_name, HAIRS[hair_name])
    before = dict(c.px)
    if kind == "beard":  # ends at row 21 with a two-pixel chin shadow, so the head keeps a neck
        c.shape({13: [(11, 11), (20, 20)], 14: [(11, 11), (20, 20)], 15: [(11, 11), (20, 20)],
                 16: [(11, 12), (19, 20)], 17: [(11, 13), (18, 20)],
                 18: (11, 20), 19: (12, 19), 20: (12, 19), 21: (13, 18)}, main)
        c.dots([(12, 19), (18, 20), (14, 21), (17, 21), (13, 20), (11, 16)], light)
        c.dots([(15, 21), (16, 21)], mix(main, OUTLINE, 0.4))
    elif kind == "goatee":  # the lip stays on row 18 with a row of skin under it: drawn right below, it read as a big mouth
        c.shape({20: (14, 17), 21: (14, 17), 22: (15, 16)}, main)
        c.dots([(14, 21), (16, 20)], light)
    elif kind == "goatee mustache":  # round the lip on row 19, down to the chin
        c.shape({19: [(13, 14), (17, 18)], 20: (14, 17), 21: (15, 16)}, main)
        c.dots([(13, 19), (16, 20)], light)
    if kind in WITH_MUSTACHE:
        c.row(18, 13, 18, main)
        c.dots([(14, 18), (17, 18)], light)
        c.row(19, 15, 16, mix(skin[3], main, 0.45))  # a lip toned into the hair, not a bright tongue
    if hair_name == "blonde":  # close to the skin in tone: edge it where it meets the face, as the hairline does
        drawn = {p for p, col in c.px.items() if before.get(p) != col}
        edge = mix(HAIRS[hair_name][2], OUTLINE, BEARD_EDGE)
        skin_tones = {skin[1], skin[2]}
        for (x, y), col in list(c.px.items()):
            if col in (main, light) and (x, y) in drawn and any(
                    c.px.get(p) in skin_tones for p in ((x, y - 1), (x - 1, y), (x + 1, y))):
                c.px[(x, y)] = edge


def mix(a, b, t):
    """Blend two '#rrggbb' colours: t = 0 gives a, t = 1 gives b."""
    return "#" + "".join(f"{round(int(a[k:k + 2], 16) * (1 - t) + int(b[k:k + 2], 16) * t):02x}" for k in (1, 3, 5))


def glasses(c, skin, frame):
    """Round frames over the finished face and hair: a 3 x 2 lens with the eye in its middle column.

    Drawn last so the outer rims sit on top of the side hair and the hairline pass never sees them.
    The lens is the skin lightened towards LENS by a fixed step in brightness, so it reads as glass and not
    as the white of an eye. A fixed share of the way to LENS lit darker skin far more than fair skin: on
    darker skin the lenses showed as pale patches round the eyes.
    """
    headroom = luma(LENS) - luma(skin[1])
    if headroom >= 40:
        lens = mix(skin[1], LENS, min(0.55, 22 / headroom))
    else:  # fair skin is nearly as bright as LENS: lightening it left near-white lenses that read as eye whites
        lens = mix(skin[1], GLASS_TINT, 0.35)
    for x0 in (11, 16):
        c.rect(x0 + 1, 14, 3, 2, lens)
        c.rect(x0 + 2, 14, 1, 2, EYE)
        c.row(13, x0 + 1, x0 + 3, frame)
        c.row(16, x0 + 1, x0 + 3, frame)
    c.rect(11, 14, 1, 2, frame)
    c.rect(20, 14, 1, 2, frame)
    c.row(14, 15, 16, frame)  # the inner rims stop here and double as the bridge; (15, 15) and (16, 15) stay skin


def hairline(c, skin, h, strong):
    """Edge the hair where it meets skin. Strong (the outline colour) where hair and skin are close in tone."""
    base, hl, dark = h
    skin_tones = {skin[1], skin[2]}
    edge = OUTLINE if strong else dark
    for (x, y), col in list(c.px.items()):
        if col in (base, hl) and any(c.px.get(p) in skin_tones for p in ((x, y + 1), (x - 1, y), (x + 1, y))):
            c.px[(x, y)] = edge


def inside(x, y):
    return 0 <= x < GRID and 0 <= y < GRID


def draw(a):
    """The avatar as GRID rows of '#rrggbb' or None (transparent)."""
    c = Canvas()
    skin, h = SKINS[a["skin"]], HAIRS[a["hair_color"]]
    hair_back(c, a["gender"], a["hair_length"], h)
    body(c, skin, OUTFITS[a["outfit"]], a["gender"])
    head(c, a["skin"], a["gender"], a["facial_hair"], a["hair_length"])
    if a["glasses"] == "none":  # the top rim sits one row under the brows and would fuse with them
        c.row(12, 12, 13, h[2])
        c.row(12, 18, 19, h[2])
    hair_front(c, a["gender"], a["hair_length"], h)
    hairline(c, skin, h, strong=a["skin"] == "darker" and a["hair_color"] == "brown")
    facial_hair(c, a["facial_hair"], a["skin"], a["hair_color"])
    if a["glasses"] != "none":
        glasses(c, skin, frame_colour(a["glasses"], a["skin"]))
    c.px = {p: v for p, v in c.px.items() if inside(*p)}
    figure = set(c.px)
    for (x, y) in figure:
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            p = (x + dx, y + dy)
            if inside(*p) and p not in figure:
                c.px[p] = OUTLINE
    return [[c.px.get((x, y)) for x in range(GRID)] for y in range(GRID)]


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
    for (colour, length, glasses), outfit, beard in zip(looks, outfits, facial):
        group.append({"gender": gender, "skin": skin, "hair_length": length, "outfit": outfit, "facial_hair": beard,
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
        "description": "Master index of the bundled pixel-art avatars. One record per PNG in this folder.",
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
def write_text(path, text):
    path.write_text(text, encoding="utf-8", newline="\r\n")  # the repository keeps text files CRLF


def to_png(grid, path):
    small = Image.new("RGBA", (GRID, GRID), (0, 0, 0, 0))
    for y, row in enumerate(grid):
        for x, col in enumerate(row):
            if col:
                small.putpixel((x, y), tuple(int(col[k:k + 2], 16) for k in (1, 3, 5)) + (255,))
    small.resize((PNG_SIDE, PNG_SIDE), Image.Resampling.NEAREST).save(path, optimize=True)


def to_svg(grid, title):
    parts = [
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {GRID} {GRID}" width="{PNG_SIDE}" height="{PNG_SIDE}" '
        f'shape-rendering="crispEdges" role="img" aria-label="{title}">',
        f"<title>{title}</title>",
    ]
    for y, row in enumerate(grid):
        x = 0
        while x < GRID:
            col = row[x]
            if col is None:
                x += 1
                continue
            run = 1
            while x + run < GRID and row[x + run] == col:
                run += 1
            parts.append(f'<rect x="{x}" y="{y}" width="{run}" height="1" fill="{col}"/>')
            x += run
    parts.append("</svg>")
    return "\n".join(parts) + "\n"


def contact_sheet(grids, path, scale=5, cols=14, gap=8):
    cell = GRID * scale
    rows = (len(grids) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * (cell + gap) + gap, rows * (cell + gap) + gap), (236, 236, 240, 255))
    for i, grid in enumerate(grids):
        ox, oy = gap + (i % cols) * (cell + gap), gap + (i // cols) * (cell + gap)
        sheet.paste((250, 250, 252, 255), (ox, oy, ox + cell, oy + cell))
        for y, row in enumerate(grid):
            for x, col in enumerate(row):
                if col:
                    rgb = tuple(int(col[k:k + 2], 16) for k in (1, 3, 5)) + (255,)
                    sheet.paste(rgb, (ox + x * scale, oy + y * scale, ox + (x + 1) * scale, oy + (y + 1) * scale))
    sheet.save(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT, help="library folder for the PNGs and master.json (default: the bundled library)")
    parser.add_argument("--svg-dir", type=Path, help="also write each avatar as an SVG here")
    parser.add_argument("--sheet", type=Path, help="also write a contact sheet PNG of every avatar here")
    args = parser.parse_args()

    avatars = build_set()
    grids = [draw(a) for a in avatars]
    args.out.mkdir(parents=True, exist_ok=True)
    for a, grid in zip(avatars, grids):
        to_png(grid, args.out / a["file"])
    write_text(args.out / "master.json", json.dumps(master(avatars), indent=1, ensure_ascii=False) + "\n")

    if args.svg_dir:
        args.svg_dir.mkdir(parents=True, exist_ok=True)
        for a, grid, r in zip(avatars, grids, master(avatars)["avatars"]):
            beard = "" if r["facial_hair"] == "none" else f", {r['facial_hair']}"
            hair = "bald" if r["hair"] == "bald" else f"{r['hair']} hair"
            title = f"{r['skin_tone']} {r['gender_presentation']}, {hair}{beard}, {r['outfit']}"
            write_text(args.svg_dir / (Path(a["file"]).stem + ".svg"), to_svg(grid, title))
    if args.sheet:
        contact_sheet(grids, args.sheet)

    wanted = {a["file"] for a in avatars}
    stale = sorted(p.name for p in args.out.glob("*.png") if p.name not in wanted)
    print(f"Wrote {len(avatars)} avatars and master.json to {args.out}")
    if stale:
        print(f"{len(stale)} PNG(s) in that folder are not in master.json; delete them: {', '.join(stale[:5])}{' ...' if len(stale) > 5 else ''}")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
