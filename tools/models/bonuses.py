"""The bonuses aboard, a model to each kind, built in Blender: exec this file in the live Blender
(it reads kit.py beside it), or run it headless and save the file it builds:

    blender -b --factory-startup -P tools/models/bonuses.py \
        --python-expr "import bpy; bpy.ops.wm.save_as_mainfile(filepath='Assets/Art/Models/bonuses/Source~/bonuses.blend')"

LooseView draws a kind of bonus by the part named for its file (Data/bonuses/NAME.json: bonus_NAME),
else by the part named for its icon (its "icon": bonus_ICON), else as the plain cylinder of its
colour; the part as large as fits in the kind's size unstretched (its radius round, its height
up), standing on the deck under the bonus's spot. Each part stands on its pivot, about 30 cm each
way. Its Glow pieces are painted at run time in the kind's mark and lit by it, so the kinds still
read by their colours across a deck. The first five are the Rust game's own (its
tools/models/bonuses.py, ADR 0076), named for their icons as it names them; the six after are
made here, one for each of its six passive kinds (its ADR 0109), named for the kind's file, since
those kinds show the first five's icons again.

bonus_heart         - Double life: a cork life jacket of 1912, its blocks in white canvas, its tapes painted
bonus_jump          - High jump: a coiled steel spring between a wooden foot and a painted cap
bonus_anchor        - Steady: an Admiralty anchor stood on its crown, its palms painted
bonus_arm           - Strong arms: a ball dumbbell lying on the deck, painted bands on its grip and bells
bonus_foot          - Sure footing: a laced leather boot on a dark sole, its laces painted
bonus_sprint        - Sprint: a nickel stopwatch in a turned wooden stand, its bezel, crown and button painted
bonus_slide_tackle  - Slide tackle: a laced leather football of eight panels, every other one painted
bonus_brace_kick    - Brace kick: a painted horseshoe stood on its toe in a wooden block, its nails bright
bonus_undertow      - Undertow: a hank of heaving line, a painted monkey's fist on top of it
bonus_heavy_hands   - Heavy hands: a sledgehammer stood on its painted head, its handle wrapped at the grip
bonus_finder        - Finder: a brass spyglass on a wooden tripod, painted bands at its draws
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR  # noqa: F821
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

# How far apart the parts stand in the file, to be seen side by side.
SPACING = 0.45


def loft(sections, caps=True):
    """A solid through closed sections of as many points each, one after another."""
    bm = bmesh.new()
    rings = [[bm.verts.new(point) for point in section] for section in sections]
    count = len(sections[0])
    for lower, upper in zip(rings, rings[1:]):
        for index in range(count):
            after = (index + 1) % count
            bm.faces.new((lower[index], lower[after], upper[after], upper[index]))
    if caps:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    return bm


def placed(bm, x_axis, y_axis, z_axis, at):
    """A form made about the origin laid along other axes, its origin at a point."""
    frame = Matrix(
        (
            (x_axis[0], y_axis[0], z_axis[0], at[0]),
            (x_axis[1], y_axis[1], z_axis[1], at[1]),
            (x_axis[2], y_axis[2], z_axis[2], at[2]),
            (0.0, 0.0, 0.0, 1.0),
        )
    )
    return move(bm, matrix=frame)


def ball(radius, centre, rings=10, segments=20):
    """A sphere."""
    profile = [(radius * math.sin(math.pi * k / rings), -radius * math.cos(math.pi * k / rings)) for k in range(rings + 1)]
    return move(lathe(profile, segments, "Z"), centre)


def ring_of(centre, radius, bar, plane, sides=8, steps=32):
    """A closed ring of round bar about a centre, in a plane."""
    return tube(arc(centre, radius, 0.0, 360.0, steps, plane=plane)[:-1], bar, sides, closed=True)


def life_jacket(at):
    """Two panels of cork blocks, a chest's depth apart, joined over the shoulders by tapes and
    tied about the waist: the jacket as it hangs on its wearer, nobody in it."""
    owner = part("bonus_heart", at)
    blocks = []
    rows = (0.045, 0.125, 0.205)
    for depth in (-0.065, 0.065):
        for x in (-0.058, 0.058):
            for z in rows:
                blocks.append(box((0.104, 0.05, 0.074), (x, depth, z), bevel=0.012, segments=3))
    # The collar's blocks over the top row, narrower, leaving the neck between them.
    for depth in (-0.065, 0.065):
        for x in (-0.07, 0.07):
            blocks.append(box((0.07, 0.048, 0.05), (x, depth, 0.268), bevel=0.012, segments=3))
    mesh(owner, "Linen", join(*blocks))

    tapes = []
    # Over each shoulder, from the front collar to the back.
    for x in (-0.07, 0.07):
        tapes.append(tube(arc((x, 0.0, 0.285), 0.07, 0.0, 180.0, 14, plane="YZ"), 0.01, 8))
    # About the waist, outside both panels, and its bow's two loops at the front.
    waist = [Vector((0.118 * math.cos(a), 0.098 * math.sin(a), 0.165)) for a in (2.0 * math.pi * k / 40 for k in range(40))]
    tapes.append(tube(waist, 0.009, 8, closed=True))
    for side in (-1.0, 1.0):
        loop = [
            Vector((side * (0.006 + 0.028 * (1 - math.cos(a))), -0.105 - 0.004 * math.sin(a), 0.165 + 0.02 * math.sin(a)))
            for a in (2.0 * math.pi * k / 16 for k in range(16))
        ]
        tapes.append(tube(loop, 0.006, 6, closed=True))
    mesh(owner, "Glow", join(*tapes))
    return owner


def spring(at):
    """A compression spring of round bar, its ends ground flat, on a turned wooden foot and under
    a painted cap."""
    owner = part("bonus_jump", at)
    mesh(owner, "Wood", cylinder(0.12, 0.03, 32, bevel=0.006))
    turns, low, high, coil, bar = 5.0, 0.03 + 0.013, 0.255 - 0.013, 0.085, 0.013
    steps = int(turns * 24)
    points = []
    for step in range(steps + 1):
        share = step / steps
        angle = 2.0 * math.pi * turns * share
        # The first and last quarter turn lie level: a spring's closed ends.
        rise = min(max((share * turns - 0.25) / (turns - 0.5), 0.0), 1.0)
        points.append(Vector((coil * math.cos(angle), coil * math.sin(angle), low + (high - low) * rise)))
    mesh(owner, "Bright", tube(points, bar, 10))
    mesh(owner, "Glow", cylinder(0.105, 0.03, 32, bevel=0.008, base=0.255))
    return owner


def anchor(at):
    """An Admiralty anchor stood on its crown: its shank up to the ring, the stock across it
    near the top, the arms swept up either side to their palms."""
    owner = part("bonus_anchor", at)
    bar = 0.017
    # The arms' arc, its foot on the deck.
    centre, sweep = Vector((0.0, 0.0, 0.117)), 0.1
    arms = arc(centre, sweep, 200.0, 340.0, 20, plane="XZ")
    iron = [
        tube(arms, bar, 10),
        lathe([(0.0, 0.02), (0.021, 0.02), (0.018, 0.12), (0.014, 0.25), (0.0, 0.258)], 14, "Z"),
        tube([Vector((0.0, -0.11, 0.228)), Vector((0.0, 0.11, 0.228))], 0.0095, 10),
        ball(0.017, (0.0, -0.112, 0.228), 8, 12),
        ball(0.017, (0.0, 0.112, 0.228), 8, 12),
        tube(arc((0.0, 0.0, 0.277), 0.022, 0.0, 360.0, 24, plane="XZ")[:-1], 0.0075, 8, closed=True),
        ball(0.026, (0.0, 0.0, 0.026), 8, 14),
    ]
    mesh(owner, "Iron", join(*iron))
    palms = []
    for end in (200.0, 340.0):
        angle = math.radians(end)
        tip = centre + Vector((sweep * math.cos(angle), 0.0, sweep * math.sin(angle)))
        # Along the arm toward its tip, across the arm's plane, and out of the palm's face.
        along = Vector((-math.sin(angle), 0.0, math.cos(angle))) * (1.0 if end > 270.0 else -1.0)
        across = Vector((0.0, 1.0, 0.0))
        face = along.cross(across)
        outline = [(-0.04, 0.0), (0.0, 0.042), (0.048, 0.022), (0.068, 0.0), (0.048, -0.022), (0.0, -0.042)]
        palm = prism(outline, 0.012, "Z", bevel=0.003, segments=1)
        palms.append(placed(palm, along, across, face, tip - along * 0.012))
    mesh(owner, "Glow", join(*palms))
    return owner


def dumbbell(at):
    """A ball dumbbell lying on the deck: two cast bells on a steel bar, the grip and a band
    round each bell painted."""
    owner = part("bonus_arm", at)
    bell, reach, band = 0.058, 0.1, 0.006
    # It lies on its bands, which stand a little proud of the bells.
    lift = bell + band * 0.5
    iron = [ball(bell, (side * reach, 0.0, lift), 12, 24) for side in (-1.0, 1.0)]
    iron += [lathe([(0.0, 0.0), (0.024, 0.0), (0.024, 0.012), (0.0, 0.012)], 20, "X") for _ in (0, 1)]
    move(iron[2], (reach - bell - 0.006, 0.0, lift))
    move(iron[3], (-reach + bell - 0.006, 0.0, lift))
    mesh(owner, "Iron", join(*iron))
    mesh(owner, "Bright", move(lathe([(0.0, -0.06), (0.013, -0.06), (0.013, 0.06), (0.0, 0.06)], 16, "X"), (0.0, 0.0, lift)))
    bands = [move(lathe([(0.0, -0.035), (0.016, -0.035), (0.016, 0.035), (0.0, 0.035)], 16, "X"), (0.0, 0.0, lift))]
    for side in (-1.0, 1.0):
        band_ = tube(arc((0.0, 0.0, 0.0), bell - band * 0.5, 0.0, 360.0, 32, plane="YZ")[:-1], band, 8, closed=True)
        bands.append(move(band_, (side * reach, 0.0, lift)))
    mesh(owner, "Glow", join(*bands))
    return owner


# A boot's last, heel to toe: (x, half width, height of the upper over the sole).
LAST = [
    (-0.128, 0.022, 0.045),
    (-0.124, 0.033, 0.066),
    (-0.112, 0.041, 0.078),
    (-0.085, 0.044, 0.082),
    (-0.045, 0.043, 0.085),
    (-0.005, 0.045, 0.075),
    (0.035, 0.050, 0.058),
    (0.075, 0.052, 0.048),
    (0.105, 0.050, 0.042),
    (0.125, 0.043, 0.036),
    (0.14, 0.032, 0.029),
    (0.149, 0.016, 0.018),
]
SOLE = 0.024
SHAFT_AT, SHAFT_TOP = -0.074, 0.215


def boot(at):
    """A laced leather boot of a deckhand's on a thick dark sole, its shaft up over the ankle."""
    owner = part("bonus_foot", at)
    outline = [(x, -(w + 0.006)) for x, w, _ in LAST] + [(x, w + 0.006) for x, w, _ in reversed(LAST)]
    sole = prism(outline, SOLE, "Z", bevel=0.004, segments=2)
    mesh(owner, "Coal", move(sole, (0.0, 0.0, SOLE / 2)))

    sections = []
    for x, w, h in LAST:
        section = []
        for k in range(17):
            t = math.pi * k / 16
            c, s = math.cos(t), math.sin(t)
            section.append((x, w * math.copysign(abs(c) ** 0.6, c), SOLE - 0.002 + h * abs(s) ** 0.8))
        sections.append(section)
    upper = loft(sections)
    shaft = lathe(
        [(0.0, 0.03), (0.046, 0.03), (0.047, 0.12), (0.045, SHAFT_TOP), (0.039, SHAFT_TOP), (0.039, SHAFT_TOP - 0.025), (0.0, SHAFT_TOP - 0.025)],
        20,
        "Z",
    )
    move(shaft, matrix=Matrix.Translation((SHAFT_AT, 0.0, 0.0)) @ Matrix.Diagonal((1.0, 0.92, 1.0, 1.0)))
    heel_tab = box((0.012, 0.022, 0.04), (SHAFT_AT - 0.047, 0.0, SHAFT_TOP - 0.004), bevel=0.004)
    mesh(owner, "Leather", join(upper, shaft, heel_tab))

    # The laces crossed up the shaft's front and over the instep, and a bow at the top.
    front = SHAFT_AT + 0.046
    eyelets = [(front + 0.004 + 0.016 * (5 - k) / 5 * 1.4, 0.019, 0.1 + 0.022 * k) for k in range(6)]
    laces = []
    for (x0, y0, z0), (x1, y1, z1) in zip(eyelets, eyelets[1:]):
        laces.append(tube([Vector((x0, -y0, z0)), Vector((x1, y1, z1))], 0.0035, 6))
        laces.append(tube([Vector((x0, y0, z0)), Vector((x1, -y1, z1))], 0.0035, 6))
    tongue_top = eyelets[-1]
    for side in (-1.0, 1.0):
        loop = [
            Vector((tongue_top[0] + 0.006 + 0.012 * math.sin(a), side * (0.012 + 0.014 * (1 - math.cos(a))), tongue_top[2] + 0.012 * math.sin(a)))
            for a in (2.0 * math.pi * k / 14 for k in range(14))
        ]
        laces.append(tube(loop, 0.0035, 6, closed=True))
    mesh(owner, "Glow", join(*laces))
    return owner


def stopwatch(at):
    """A nickel stopwatch stood upright in a turned wooden stand, its white dial toward -Y: a
    painted bezel round the dial, its crown and its start button painted, the bow over the crown."""
    owner = part("bonus_sprint", at)
    radius, thick = 0.095, 0.04
    middle = 0.03 + radius
    # The stand: an oval foot and a cradle of two cheeks the case sits between.
    foot = box((0.21, 0.11, 0.026), (0.0, 0.0, 0.013), bevel=0.008, segments=3)
    cheeks = [box((0.04, 0.07, 0.055), (side * 0.07, 0.0, 0.05), bevel=0.01, segments=2) for side in (-1.0, 1.0)]
    mesh(owner, "Wood", join(foot, *cheeks))
    # The case, its back rounded, the stem and the bow over the crown.
    case = lathe(
        [(0.0, -thick / 2), (radius - 0.01, -thick / 2), (radius, -thick / 2 + 0.008), (radius, thick / 2 - 0.006), (radius - 0.012, thick / 2), (0.0, thick / 2 + 0.004)],
        48,
        "Y",
    )
    move(case, (0.0, 0.0, middle))
    top = middle + radius
    stem = cylinder(0.011, 0.02, 16, base=top - 0.004)
    bow = ring_of((0.0, 0.0, top + 0.045), 0.032, 0.0045, "XZ", 8, 32)
    mesh(owner, "Bright", join(case, stem, bow))
    # The dial, let in behind the bezel, a hair proud of the case's face.
    dial = cylinder(radius - 0.014, 0.002, 48, "-Y", base=thick / 2 - 0.0005)
    mesh(owner, "White", move(dial, (0.0, 0.0, middle)))
    # Its marks every five seconds, the two hands from a boss at its middle.
    marks = []
    face = -(thick / 2 + 0.0025)
    for k in range(12):
        angle = 2.0 * math.pi * k / 12
        long_ = 0.014 if k % 3 == 0 else 0.008
        mark = box((0.003, 0.0012, long_), (0.0, 0.0, 0.0))
        bmesh.ops.rotate(mark, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(-angle, 3, "Y"), verts=mark.verts)
        reach = radius - 0.024 - long_ / 2
        marks.append(move(mark, (reach * math.sin(angle), face, middle + reach * math.cos(angle))))
    for length, width, angle in ((0.062, 0.003, 0.7), (0.04, 0.0045, -1.9)):
        hand = box((width, 0.0012, length), (0.0, 0.0, length / 2 - 0.008))
        bmesh.ops.rotate(hand, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(-angle, 3, "Y"), verts=hand.verts)
        marks.append(move(hand, (0.0, face - 0.001, middle)))
    marks.append(move(cylinder(0.006, 0.004, 12, "-Y"), (0.0, face + 0.001, middle)))
    mesh(owner, "Iron", join(*marks))
    # The painted bezel round the dial, the crown and the start button at the case's shoulder.
    bezel = ring_of((0.0, -thick / 2 - 0.001, middle), radius - 0.009, 0.0065, "XZ", 8, 48)
    crown = cylinder(0.019, 0.022, 20, bevel=0.004, base=top + 0.014)
    shoulder = math.radians(40.0)
    button = cylinder(0.008, 0.016, 12, bevel=0.002)
    bmesh.ops.rotate(button, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(-shoulder, 3, "Y"), verts=button.verts)
    move(button, ((radius - 0.004) * math.sin(shoulder), 0.0, middle + (radius - 0.004) * math.cos(shoulder)))
    mesh(owner, "Glow", join(bezel, crown, button))
    return owner


def football(at):
    """A laced leather football of 1912, eight panels from pole to pole, every other one painted,
    lying on the deck with its poles tipped off the upright; its lacing across one seam."""
    owner = part("bonus_slide_tackle", at)
    radius, panels, rings, steps = 0.11, 8, 16, 6
    tilt = Matrix.Rotation(math.radians(28.0), 4, "X") @ Matrix.Rotation(math.radians(15.0), 4, "Z")
    lift = Matrix.Translation((0.0, 0.0, radius))
    leather, painted = [], []
    for panel in range(panels):
        bm = bmesh.new()
        top = bm.verts.new((0.0, 0.0, radius))
        bottom = bm.verts.new((0.0, 0.0, -radius))
        grid = []
        for ring in range(1, rings):
            polar = math.pi * ring / rings
            row = []
            for step in range(steps + 1):
                share = step / steps
                around = 2.0 * math.pi * (panel + share) / panels
                # Each panel stands a little proud along its middle: leather stitched over a bladder.
                swell = radius * (1.0 + 0.035 * math.sin(math.pi * share) * math.sin(polar))
                row.append(bm.verts.new((swell * math.sin(polar) * math.cos(around), swell * math.sin(polar) * math.sin(around), swell * math.cos(polar))))
            grid.append(row)
        for step in range(steps):
            bm.faces.new((top, grid[0][step], grid[0][step + 1]))
            bm.faces.new((bottom, grid[-1][step + 1], grid[-1][step]))
        for ring in range(len(grid) - 1):
            for step in range(steps):
                bm.faces.new((grid[ring][step], grid[ring + 1][step], grid[ring + 1][step + 1], grid[ring][step + 1]))
        move(bm, matrix=lift @ tilt)
        (painted if panel % 2 else leather).append(bm)
    mesh(owner, "Leather", join(*leather), 25.0)
    mesh(owner, "Glow", join(*painted), 25.0)
    # The lacing: a slit along a seam near the top, its lace crossed over it eight times.
    laces = []
    seam = 2.0 * math.pi * 0 / panels
    for k in range(8):
        polar_a = math.radians(30.0 + 5.0 * k)
        polar_b = math.radians(30.0 + 5.0 * (k + 1))
        for side_a, side_b in ((-1.0, 1.0), (1.0, -1.0)):
            points = []
            for polar, side in ((polar_a, side_a), (polar_b, side_b)):
                around = seam + side * 0.07
                r = radius * 1.012
                points.append(Vector((r * math.sin(polar) * math.cos(around), r * math.sin(polar) * math.sin(around), r * math.cos(polar))))
            laces.append(move(tube(points, 0.0028, 6), matrix=lift @ tilt))
    mesh(owner, "Linen", join(*laces))
    return owner


def horseshoe(at):
    """A horseshoe stood on its toe in a wooden block, its heels up, painted, its nails bright."""
    owner = part("bonus_brace_kick", at)
    block = box((0.24, 0.12, 0.045), (0.0, 0.0, 0.0225), bevel=0.008, segments=3)
    mesh(owner, "Wood", block)
    outer, inner, centre = 0.115, 0.068, 0.045 - 0.022 + 0.115
    start, end = 145.0, 395.0
    steps = 30
    outline = [(outer * math.cos(math.radians(start + (end - start) * k / steps)), outer * math.sin(math.radians(start + (end - start) * k / steps))) for k in range(steps + 1)]
    # The heels squared off, then the inner edge back round the toe.
    outline += [(inner * math.cos(math.radians(end - (end - start) * k / steps)), inner * math.sin(math.radians(end - (end - start) * k / steps))) for k in range(steps + 1)]
    shoe = prism(outline, 0.026, "-Y", bevel=0.005, segments=2)
    mesh(owner, "Glow", move(shoe, (0.0, 0.0, centre)), 40.0)
    # Its nails, three to a branch, their heads standing out of its face; a groove's worth of iron round them.
    nails = []
    middle = (outer + inner) / 2
    for degrees in (200.0, 228.0, 252.0, 288.0, 312.0, 340.0):
        angle = math.radians(degrees)
        for face in (-1.0, 1.0):
            head = lathe([(0.0, 0.0), (0.0075, 0.0), (0.0065, 0.004), (0.0, 0.006)], 6, "-Y" if face < 0 else "Y")
            nails.append(move(head, (middle * math.cos(angle), face * 0.0125, centre + middle * math.sin(angle))))
    mesh(owner, "Bright", join(*nails))
    return owner


def heaving_line(at):
    """A hank of heaving line coiled down on the deck, its painted monkey's fist sat on top."""
    owner = part("bonus_undertow", at)
    rope = 0.0085
    coil, turns, steps, middle = 0.085, 3.0, 3 * 28, Vector((-0.03, 0.0, 0.0))
    points = []
    for step in range(steps + 1):
        share = step / steps
        angle = 2.0 * math.pi * turns * share
        # Each turn laid on the last, a little in, as a hank settles.
        r = coil - 0.01 * share + 0.003 * math.sin(angle * 3.0)
        points.append(middle + Vector((r * math.cos(angle), r * math.sin(angle), rope + 1.8 * rope * turns * share)))
    hank = tube(points, rope, 8)
    # The fist rests on the hank's top turn, the line's end led up into it.
    fist, wrap = 0.05, 0.011
    last = points[-1]
    fist_at = last + Vector((0.0, 0.0, rope + fist - 0.004))
    lead = tube([last, last + Vector((0.006, 0.0, 0.02)), fist_at + Vector((0.004, 0.0, -fist + 0.012))], rope, 8)
    mesh(owner, "Canvas", join(hank, lead))
    # The fist: three turns round each of three ways, over a ball they hide.
    turns_ = [ball(fist - 0.007, fist_at, 8, 14)]
    for plane in ("XY", "XZ", "YZ"):
        for offset in (-0.019, 0.0, 0.019):
            r = math.sqrt(max(fist * fist - offset * offset, 0.0)) - 0.002
            shift = {"XY": (0.0, 0.0, offset), "XZ": (0.0, offset, 0.0), "YZ": (offset, 0.0, 0.0)}[plane]
            turns_.append(ring_of(fist_at + Vector(shift), r, wrap, plane, 8, 22))
    mesh(owner, "Glow", join(*turns_))
    return owner


def sledgehammer(at):
    """A sledgehammer stood on its painted head, its hickory handle up, wrapped at the grip."""
    owner = part("bonus_heavy_hands", at)
    head = box((0.17, 0.068, 0.068), (0.0, 0.0, 0.034), bevel=0.012, segments=3)
    faces = [move(cylinder(0.03, 0.006, 20, "X", bevel=0.003), (side * 0.085 - (0.006 if side < 0 else 0.0), 0.0, 0.034)) for side in (-1.0, 1.0)]
    mesh(owner, "Glow", join(head, *faces))
    handle = lathe([(0.0, 0.06), (0.019, 0.06), (0.016, 0.09), (0.014, 0.2), (0.017, 0.27), (0.016, 0.31), (0.012, 0.315), (0.0, 0.316)], 16, "Z")
    move(handle, matrix=Matrix.Diagonal((1.0, 0.78, 1.0, 1.0)))
    mesh(owner, "Wood", handle)
    grip = lathe([(0.0, 0.21), (0.019, 0.21), (0.0195, 0.25), (0.0195, 0.29), (0.019, 0.305), (0.0, 0.305)], 16, "Z")
    move(grip, matrix=Matrix.Diagonal((1.0, 0.82, 1.0, 1.0)))
    ferrule = cylinder(0.021, 0.012, 16, bevel=0.002, base=0.066)
    move(ferrule, matrix=Matrix.Diagonal((1.0, 0.8, 1.0, 1.0)))
    mesh(owner, "Leather", grip)
    mesh(owner, "Bright", ferrule)
    return owner


def spyglass(at):
    """A brass spyglass drawn out on a wooden tripod, its barrel in leather, painted bands at its draws."""
    owner = part("bonus_finder", at)
    head_at = Vector((0.0, 0.0, 0.16))
    # The tripod: three legs splayed from its head to feet on the deck.
    legs, feet = [], []
    for k in range(3):
        angle = math.radians(90.0 + 120.0 * k)
        foot = Vector((0.11 * math.cos(angle), 0.11 * math.sin(angle), 0.0))
        top = head_at + Vector((0.018 * math.cos(angle), 0.018 * math.sin(angle), -0.01))
        legs.append(tube([foot + Vector((0.0, 0.0, 0.012)), top], 0.007, 8))
        feet.append(move(cylinder(0.008, 0.014, 8, bevel=0.002), foot))
    mesh(owner, "Wood", join(*legs))
    yoke = cylinder(0.02, 0.02, 16, bevel=0.003, base=head_at.z - 0.02)
    # The glass, tipped up toward its objective (+X), its pivot over the tripod's head.
    tip = Matrix.Translation(head_at + Vector((0.0, 0.0, 0.03))) @ Matrix.Rotation(math.radians(-18.0), 4, "Y")
    barrel = lathe([(0.0, -0.06), (0.03, -0.06), (0.03, 0.12), (0.0, 0.12)], 24, "X")
    brass = [
        lathe([(0.0, 0.11), (0.033, 0.11), (0.034, 0.122), (0.034, 0.16), (0.031, 0.165), (0.0, 0.165)], 24, "X"),
        lathe([(0.0, -0.13), (0.024, -0.13), (0.024, -0.06), (0.0, -0.06)], 20, "X"),
        lathe([(0.0, -0.19), (0.019, -0.19), (0.019, -0.13), (0.0, -0.13)], 20, "X"),
        lathe([(0.0, -0.205), (0.013, -0.205), (0.016, -0.195), (0.016, -0.19), (0.0, -0.19)], 16, "X"),
        lathe([(0.0, -0.012), (0.034, -0.012), (0.034, 0.012), (0.0, 0.012)], 20, "X"),
    ]
    painted = [
        lathe([(0.0, -0.068), (0.0335, -0.068), (0.0335, -0.056), (0.0, -0.056)], 24, "X"),
        lathe([(0.0, -0.138), (0.0275, -0.138), (0.0275, -0.126), (0.0, -0.126)], 20, "X"),
        lathe([(0.0, -0.198), (0.0225, -0.198), (0.0225, -0.188), (0.0, -0.188)], 20, "X"),
        lathe([(0.0, 0.095), (0.0335, 0.095), (0.0335, 0.108), (0.0, 0.108)], 24, "X"),
    ]
    glass = cylinder(0.028, 0.002, 24, "X", base=0.163)
    for item in [barrel, glass, *brass, *painted]:
        move(item, matrix=tip)
    mount = box((0.02, 0.05, 0.03), (0.0, 0.0, head_at.z + 0.01), bevel=0.004)
    mesh(owner, "Leather", barrel)
    mesh(owner, "Brass", join(*brass, yoke, mount, *feet))
    mesh(owner, "Glass", glass)
    mesh(owner, "Glow", join(*painted))
    return owner


clear()
stage()
for index, make in enumerate((life_jacket, spring, anchor, dumbbell, boot, stopwatch, football, horseshoe, heaving_line, sledgehammer, spyglass)):
    make((index * SPACING, 0.0, 0.0))
print("bonuses: triangles", triangles())
