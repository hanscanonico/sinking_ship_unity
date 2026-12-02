#!/usr/bin/env python3
"""`make textures`: fetch the scanned CC0 material sets the ship is painted with and pack them
for HDRP into Assets/Art/Textures/NAME/.

Every set is a Poly Haven texture (polyhaven.com, CC0), listed in SETS below and recorded in
Assets/Art/SOURCES.md. For each one this writes

  NAME_base.jpg    base colour, sRGB
  NAME_normal.jpg  tangent-space normal, OpenGL (Y up) as Unity reads it
  NAME_mask.png    HDRP's mask map: R metallic, G ambient occlusion, B detail mask, A smoothness

from the source's diffuse, nor_gl and arm (AO, roughness, metal) maps, and nothing else: no
map is painted or generated. What the table can ask of a set:

  size    the edge of the packed maps, in pixels
  turn    a quarter turn, so the scan's seams run the way the ship's do (the normals turn too)
  plain   the base colour as its luminance about a mean, so a paint's colour is the
          material's tint and the scan gives only its wear (after floor, where a set has both)
  matte   no metal in the mask: a painted surface is its paint
  floor   no texel darker than this share of the mean, and no occlusion or roughness under it: lifts the scan's
          dirt out of clean snow

It also writes two maps derived from those scans: macro_detail.png, a detail map of slow
blotches (the smoothness of rusty_metal_sheet, blurred) laid over large surfaces many metres
to a tile so a deck does not repeat every two; and waterline_rust_base.png, the rust of
rusty_metal_04 with an alpha that keeps it to a band, for the decal along her waterline.

And some that are no scan and no picture: smoke_base.png, a puff of a funnel's smoke worked out
of sines (PUFF); drop_base.png, a drop of white water, a soft round disc (drop()); ripples_normal.png and ripples_detail.png, the slopes
of a sum of sine waves that tile (RIPPLES below), for the water standing in her rooms; and
froth_base.png, the frayed white of the lip at a front of her first water running across a
floor (FROTH). They are arithmetic, as her meshes are, and the only maps here with no source.

Needs Pillow (`pip install pillow`). Downloads are kept in CACHE (default: a folder in the
system's temp directory) and fetched once. The requests carry a generic User-Agent and
nothing of this project.
"""

import argparse
import math
import os
import sys
import tempfile
import urllib.request

from PIL import Image, ImageChops, ImageFilter, ImageOps

AGENT = "texture-fetch/1.0"
SOURCE = "https://dl.polyhaven.org/file/ph-assets/Textures/{kind}/{res}/{name}/{name}_{map}_{res}.{kind}"

# name in Assets/Art/Textures: (Poly Haven asset, size, options)
SETS = {
    "deck_planks": ("wooden_planks", 2048, {}),
    "painted_plate": ("blue_metal_plate", 2048, {"turn": True, "plain": 0.92, "matte": True}),
    "painted_iron": ("green_metal_rust", 1024, {"plain": 0.92, "matte": True}),
    "matchboard": ("white_planks_clean", 2048, {"matte": True}),
    "cabin_floor": ("plank_flooring_04", 2048, {"turn": True, "matte": True}),
    "worn_steel": ("metal_plate_02", 2048, {}),
    "hold_planks": ("weathered_brown_planks", 2048, {"matte": True}),
    "chequer_plate": ("metal_plate", 1024, {}),
    "joinery": ("rosewood_veneer1", 2048, {"matte": True}),
    "tweed": ("poly_wool_herringbone", 1024, {"plain": 0.735, "matte": True}),
    "canvas": ("rough_linen", 1024, {"plain": 0.9, "matte": True}),
    "damask": ("quatrefoil_jacquard_fabric", 1024, {"plain": 0.92, "matte": True}),
    "ice": ("snow_02", 2048, {"floor": 0.85, "plain": 0.85, "matte": True}),
    "panelling": ("wooden_panels", 2048, {"plain": 0.9, "matte": True}),
    "wall_tile": ("long_white_tiles", 2048, {"turn": True, "matte": True}),
    "floor_tile": ("checkered_pavement_tiles", 2048, {"matte": True}),
    "quarry_tile": ("terracotta_floor_tiles", 2048, {"matte": True}),
    "carpet": ("dirty_carpet", 1024, {"plain": 0.9, "matte": True}),
}

MACRO_FROM = "rusty_metal_sheet"
# How far either side of a half the slow blotches run, at most, out of 255.
SPREAD = 48.0
RUST_FROM = "rusty_metal_04"


def fetch(cache, name, which, res, kind="jpg"):
    """One map of a Poly Haven texture, downloaded once into the cache."""
    path = os.path.join(cache, "{}_{}_{}.{}".format(name, which, res, kind))
    if not os.path.exists(path):
        url = SOURCE.format(kind=kind, res=res, name=name, map=which)
        request = urllib.request.Request(url, headers={"User-Agent": AGENT})
        with urllib.request.urlopen(request) as answer, open(path + ".part", "wb") as out:
            out.write(answer.read())
        os.replace(path + ".part", path)
        print("fetched", url)
    return Image.open(path)


def sized(image, size):
    return image if image.size == (size, size) else image.resize((size, size), Image.LANCZOS)


def mean(band):
    histogram = band.histogram()
    return sum(level * count for level, count in enumerate(histogram)) / max(1, sum(histogram))


def plain(base, level):
    """
    A base colour as its luminance about a level (0..1), its swings damped: a paint to tint,
    the scan giving only where it is worn, chalked or stained.
    """
    grey = base.convert("L")
    centre = max(1.0, mean(grey))
    grey = grey.point(lambda value: max(0, min(255, int(255.0 * level * (1.0 + 0.2 * (value - centre) / centre) + 0.5))))
    return Image.merge("RGB", (grey, grey, grey))


def floored(base, share):
    """A base colour with its darks, and the mask of them, — every texel under a share of the mean luminance, and a texel round
    it — taken by the scan's own colour about them, blurred: the dirt goes out of clean snow, its grain stays."""
    grey = base.convert("L")
    least = share * mean(grey)
    dark = grey.point(lambda value: 255 if value < least else 0).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(2))
    about = base.filter(ImageFilter.GaussianBlur(6))
    return Image.composite(about, base, dark), dark


def turned(image):
    return image.transpose(Image.ROTATE_90)


def turned_normal(normal):
    """A normal map a quarter turn round with its picture: what pointed right points up."""
    red, green, blue = turned(normal).split()
    return Image.merge("RGB", (ImageChops.invert(green), red, blue))


def pack(cache, out, name, source, size, options):
    res = "2k" if size > 1024 else "1k"
    base = sized(fetch(cache, source, "diff", res).convert("RGB"), size)
    normal = sized(fetch(cache, source, "nor_gl", res).convert("RGB"), size)
    arm = sized(fetch(cache, source, "arm", res).convert("RGB"), size)
    if options.get("turn"):
        base, normal, arm = turned(base), turned_normal(normal), turned(arm)
    if "floor" in options:
        base, dirt = floored(base, options["floor"])
        # Its dirt lies in grooves: they are laid flat in the normals with it, and so does every slope steeper
        # than a snow's grain, a groove's walls.
        steep = normal.split()[2].point(lambda value: 255 if value < 236 else 0)
        grooves = ImageChops.lighter(dirt, steep.filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(3)))
        normal = Image.composite(Image.new("RGB", normal.size, (128, 128, 255)), normal, grooves)
    # After the floor, which finds the scan's dirt by its own darks: what the floor's blur leaves
    # of a long mark is damped with the rest of the scan's swings.
    if "plain" in options:
        base = plain(base, options["plain"])
    occlusion, roughness, metal = arm.split()
    if options.get("matte"):
        metal = Image.new("L", arm.size, 0)
    if "floor" in options:
        # Its crevices' dirt is in the occlusion too, and they are glossier, mirroring a dark sea:
        # none darker than the floor, and none smoother than the floor of the scan's roughness.
        occlusion = occlusion.point(lambda value: max(value, int(255 * options["floor"])))
        rough = options["floor"] * mean(roughness)
        roughness = roughness.point(lambda value: int(max(value, rough)))

    # Six bits of occlusion and of smoothness are all a scan's noise holds, and pack far smaller.
    step = lambda value: (value // 4) * 4 + 2
    mask = Image.merge(
        "RGBA",
        (metal.point(step), occlusion.point(step), Image.new("L", arm.size, 255), ImageChops.invert(roughness).point(step)),
    )
    folder = os.path.join(out, name)
    os.makedirs(folder, exist_ok=True)
    base.save(os.path.join(folder, name + "_base.jpg"), quality=92, subsampling=0)
    normal.save(os.path.join(folder, name + "_normal.jpg"), quality=95, subsampling=0)
    mask.save(os.path.join(folder, name + "_mask.png"), optimize=True)
    print("packed", name, "from", source, size)


def macro(cache, out):
    """The detail map of slow blotches: R albedo and B smoothness about a half, no normal (G, A a half)."""
    slow = blotches(cache, 512, 14)
    centre = mean(slow)
    # Rolled off softly to SPREAD either side of a half: a blotch the blur left at the scan's
    # extreme is no plateau, which over a dark paint the detail map lightens to white.
    about = slow.point(lambda value: int(round(128 + SPREAD * math.tanh((value - centre) / SPREAD))))
    half = Image.new("L", about.size, 128)
    folder = os.path.join(out, "macro")
    os.makedirs(folder, exist_ok=True)
    Image.merge("RGBA", (about, half, about, half)).save(os.path.join(folder, "macro_detail.png"), optimize=True)
    print("packed macro from", MACRO_FROM)


def blotches(cache, size, blur):
    """The slow blotches of a scan's smoothness, as a tile: blurred so the blur leaves no seam."""
    rough = sized(fetch(cache, MACRO_FROM, "rough", "1k").convert("L"), size)
    wide = Image.new("L", (size * 3, size * 3))
    for row in range(3):
        for column in range(3):
            wide.paste(rough, (column * size, row * size))
    blurred = wide.filter(ImageFilter.GaussianBlur(blur)).crop((size, size, size * 2, size * 2))
    return ImageOps.autocontrast(blurred, cutoff=1)


def rust(cache, out):
    """
    The waterline's rust: the scan's colour, and an alpha that is its rust — where the scan is
    brown and not paint — kept to the patches the slow blotches of another scan leave it, and
    thinned up the band from her waterline, LINE of the way up it (MatchView.RustBelow over
    the band's height), to nothing at its top and to a wash at its foot.
    """
    size = 1024
    base = sized(fetch(cache, RUST_FROM, "diff", "1k").convert("RGB"), size)
    red, green, blue = base.split()
    rusty = ImageChops.subtract(red, blue).point(lambda value: min(255, value * 4))
    rusty = rusty.filter(ImageFilter.GaussianBlur(1.2))
    patches = blotches(cache, size, 22).point(lambda value: max(0, min(255, (value - 95) * 4)))
    rusty = ImageChops.multiply(rusty, patches)
    ramp = Image.new("L", (1, size))
    line = 1.0 / 2.8
    for row in range(size):
        height = 1.0 - row / (size - 1.0)
        if height > line:
            weight = max(0.0, 1.0 - (height - line) / (1.0 - line)) ** 1.4
        else:
            weight = 0.5 + 0.5 * (height / line) ** 0.6
        ramp.putpixel((0, row), int(255 * weight))
    ramp = ramp.resize((size, size))
    alpha = ImageChops.multiply(rusty, ramp).point(lambda value: min(255, int(value * 1.6)))
    folder = os.path.join(out, "waterline_rust")
    os.makedirs(folder, exist_ok=True)
    Image.merge("RGBA", (red, green, blue, alpha)).save(os.path.join(folder, "waterline_rust_base.png"), optimize=True)
    print("packed waterline_rust from", RUST_FROM)


# The waves of the ripples, each (turns across the tile, turns up it, height, phase): whole
# turns, so the map tiles.
RIPPLES = [
    (3, 1, 1.00, 0.3), (-2, 4, 0.80, 1.7), (5, -3, 0.55, 4.1), (1, 6, 0.50, 2.9),
    (-7, 2, 0.34, 5.3), (4, 7, 0.30, 0.9), (9, -5, 0.20, 3.6), (-6, -9, 0.18, 1.1),
    (11, 4, 0.12, 4.7), (-3, 13, 0.11, 2.2), (14, -8, 0.07, 0.5), (-12, -11, 0.06, 5.9),
]


def ripples(out):
    """The slopes of RIPPLES as a normal map, and the same as a detail map's normal (G its y, A its x)."""
    size = 256
    steep = 0.02
    normal = Image.new("RGB", (size, size))
    detail = Image.new("RGBA", (size, size))
    for row in range(size):
        v = row / size
        for column in range(size):
            u = column / size
            slope_u = 0.0
            slope_v = 0.0
            for across, up, height, phase in RIPPLES:
                swing = math.cos(2.0 * math.pi * (across * u + up * v) + phase) * height
                slope_u += swing * across
                slope_v += swing * up
            x = -slope_u * steep
            y = slope_v * steep
            length = math.sqrt(x * x + y * y + 1.0)
            red = int(round((x / length * 0.5 + 0.5) * 255))
            green = int(round((y / length * 0.5 + 0.5) * 255))
            normal.putpixel((column, row), (red, green, int(round((1.0 / length * 0.5 + 0.5) * 255))))
            detail.putpixel((column, row), (128, green, 128, red))
    folder = os.path.join(out, "ripples")
    os.makedirs(folder, exist_ok=True)
    normal.save(os.path.join(folder, "ripples_normal.png"), optimize=True)
    detail.save(os.path.join(folder, "ripples_detail.png"), optimize=True)
    print("worked out ripples")


# The billows of a puff of smoke, each (turns across, turns up, depth, phase): sines laid over
# a soft disc, so its edge is ragged and its body uneven.
PUFF = [
    (2, 1, 0.30, 0.4), (-1, 3, 0.25, 2.1), (3, -2, 0.20, 4.4), (4, 3, 0.14, 1.3),
    (-5, 2, 0.10, 3.7), (6, -5, 0.07, 5.2), (-7, -6, 0.05, 0.8), (9, 4, 0.04, 2.6),
]


# A funnel's trail is TRAIL_SIDE by TRAIL_SIDE frames of the puff, one a step of its life: its
# billows turned on by TRAIL_TURN of a phase a frame, ever softer, and fading as (1 - age) to
# TRAIL_FADE, since HDRP's lit material takes no colour, and so no fade, from a particle.
TRAIL_SIDE = 4
TRAIL_TURN = 0.45
TRAIL_FADE = 1.6


def puff_frame(image, left, top, size, turn, soft, strength):
    """One puff into IMAGE at (LEFT, TOP), SIZE square: its billows' phases on by TURN, SOFT
    of their depth, its alpha STRENGTH of the puff's."""
    for row in range(size):
        v = (row + 0.5) / size * 2.0 - 1.0
        for column in range(size):
            u = (column + 0.5) / size * 2.0 - 1.0
            billow = 0.0
            for across, up, depth, phase in PUFF:
                billow += math.sin(math.pi * (across * u + up * v) + phase + turn) * depth * soft
            # Kept inside its square however far a billow thins it, so no puff ends in a straight line.
            reach = math.sqrt(u * u + v * v) * 1.45 * (1.0 + billow * 0.35)
            body = max(0.0, 1.0 - reach)
            alpha = body * body * (3.0 - 2.0 * body) * (0.75 + billow * 0.5) * strength
            image.putpixel((left + column, top + row), (255, 255, 255, int(round(max(0.0, min(1.0, alpha)) * 255))))


def puff(out):
    """A puff of smoke: white, its alpha a soft disc broken by PUFF, falling to nothing at the
    edge; and a funnel's trail, the puff as it ages a frame at a time (TRAIL_SIDE)."""
    size = 128
    base = Image.new("RGBA", (size, size))
    puff_frame(base, 0, 0, size, 0.0, 1.0, 1.0)
    frames = TRAIL_SIDE * TRAIL_SIDE
    trail = Image.new("RGBA", (size * TRAIL_SIDE, size * TRAIL_SIDE))
    for frame in range(frames):
        age = frame / (frames - 1)
        left, top = (frame % TRAIL_SIDE) * size, (frame // TRAIL_SIDE) * size
        puff_frame(trail, left, top, size, frame * TRAIL_TURN, 1.0 - (age * 0.6), (1.0 - age) ** TRAIL_FADE)
    folder = os.path.join(out, "smoke")
    os.makedirs(folder, exist_ok=True)
    base.save(os.path.join(folder, "smoke_base.png"), optimize=True)
    trail.save(os.path.join(folder, "smoke_trail.png"), optimize=True)
    print("worked out smoke")


# The froth at a front's lip, each (turns across the tile, turns up it, depth, phase): whole
# turns, so the map tiles; two of them crossed make its lace.
FROTH = [
    (2, 1, 0.50, 0.7), (-1, 3, 0.40, 2.3), (4, -3, 0.28, 4.9), (-5, -2, 0.20, 1.4),
    (3, 6, 0.16, 3.2), (7, -4, 0.11, 5.6), (-8, 7, 0.08, 0.2), (11, 5, 0.05, 2.8),
]
FROTH_OVER = [
    (-3, 2, 0.50, 5.1), (1, -4, 0.40, 0.6), (5, 3, 0.28, 3.3), (-4, -6, 0.20, 2.0),
    (7, 1, 0.16, 4.4), (-2, 8, 0.11, 1.7), (9, -7, 0.08, 6.0), (-10, -3, 0.05, 3.9),
]


def froth(out):
    """The lip of white water at a front: white, its alpha frayed by FROTH and laced where it crosses FROTH_OVER."""
    size = 256

    def wave(table, u, v):
        total = 0.0
        for across, up, depth, phase in table:
            total += math.sin(2.0 * math.pi * (across * u + up * v) + phase) * depth
        return total

    base = Image.new("RGBA", (size, size))
    for row in range(size):
        v = row / size
        for column in range(size):
            u = column / size
            frayed = wave(FROTH, u, v)
            over = wave(FROTH_OVER, u, v)
            lace = max(0.0, 1.0 - abs(frayed - over) / 0.35)
            alpha = 0.5 + frayed * 0.35 + lace * lace * 0.35
            base.putpixel((column, row), (255, 255, 255, int(round(max(0.0, min(1.0, alpha)) * 255))))
    folder = os.path.join(out, "froth")
    os.makedirs(folder, exist_ok=True)
    base.save(os.path.join(folder, "froth_base.png"), optimize=True)
    print("worked out froth")


def drop(out):
    """A drop of white water: white, its alpha a soft round disc with no lobes, so however many fly it never reads as a flower."""
    size = 64
    base = Image.new("RGBA", (size, size))
    for row in range(size):
        v = (row + 0.5) / size * 2.0 - 1.0
        for column in range(size):
            u = (column + 0.5) / size * 2.0 - 1.0
            reach = min(1.0, math.sqrt(u * u + v * v))
            body = 1.0 - reach
            alpha = body * body * (3.0 - 2.0 * body)
            base.putpixel((column, row), (255, 255, 255, int(round(alpha * 255))))
    folder = os.path.join(out, "drop")
    os.makedirs(folder, exist_ok=True)
    base.save(os.path.join(folder, "drop_base.png"), optimize=True)
    print("worked out drop")


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--out", default=os.path.join("Assets", "Art", "Textures"))
    parser.add_argument("--cache", default=os.path.join(tempfile.gettempdir(), "texture-fetch"))
    parser.add_argument("only", nargs="*", help="the sets to pack; all of them when none is named")
    args = parser.parse_args()
    os.makedirs(args.cache, exist_ok=True)
    for name, (source, size, options) in SETS.items():
        if not args.only or name in args.only:
            pack(args.cache, args.out, name, source, size, options)
    if not args.only or "smoke" in args.only:
        puff(args.out)
    if not args.only or "drop" in args.only:
        drop(args.out)
    if not args.only or "macro" in args.only:
        macro(args.cache, args.out)
    if not args.only or "waterline_rust" in args.only:
        rust(args.cache, args.out)
    if not args.only or "ripples" in args.only:
        ripples(args.out)
    if not args.only or "froth" in args.only:
        froth(args.out)
    return 0


if __name__ == "__main__":
    sys.exit(main())
