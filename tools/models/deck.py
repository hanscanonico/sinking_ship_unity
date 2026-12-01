"""What stands on her open decks, built in the live Blender: exec this file there (it reads kit.py beside it).

Each part dresses one box of her data that stands on an open deck (Assets/Game/
DeckFurniture.cs says which box is what, by the Godot game's DeckFurniture rule): the game
sets it down on the box's foot, scaled along each axis to the box, so its sides stand where
the box's do and its top is the box's (Assets/Game/DeckFittings.cs). A part is made to the
size most of her boxes of its kind have, given beside it here (L along X, D along Y, H up
Z), its pivot on the deck under the middle of its footprint; a part with a front faces -Y.
A long piece is so many of its bays, so nothing is stretched past its look; a bench's back
and arms stand over its seat, under a step, as the Godot game's.

  skylight_bay  a bay of a skylight: its teak coaming along both sides, and over it two
                lids hinged on a brass ridge along X, each a teak frame round its glass, a
                brass glazing bar across each pane and brass guard rods along it over the
                glass (1.0 by 1.0, 0.6); a skylight is so many bays
  skylight_end  the coaming's end, closing a skylight's bays (0.06 by 1.0, 0.6)
  locker_bay    a bay of a seat locker: a teak box, a panel in its front (-Y), its slatted
                lid hinged in brass along its back (0.9 by 0.5, 0.45); a locker is so many bays
  deck_bench    a teak garden seat on cast-iron ends, its back to +Y and its arms over its
                seat, under a step (1.8 by 0.55, 0.45; its back BENCH_RISE over its seat)
  hatch_cover   a hatch's steel coaming under its tarpaulin, the tarpaulin laid over the
                hatch boards' crown and down the coaming to the battens bar that holds it
                (2.0 by 2.0, 0.6)
  hatch_cleat   a cleat on the coaming's face and its wedge driven in over the batten:
                its pivot on the face at the batten's foot, standing out toward -Y CLEAT_OUT
  towing_post   a tug's towing hook: a round post on its bolted foot under a cast head, the
                hook riding on its pin between two cheeks, its shank out aft (-X) bent down and
                up to its point under a keeper, the spring it pulls against forward of the pin,
                coiled between two plates on its rod, all under its box's top (0.6 by 0.6, 1.0)
  skylight_casing a bay of the steel casing a raised skylight stands on, where her data's box is
                taller than a skylight: white plating with a riveted butt strap at its end and
                a capping round its top, on an angle bar along the deck (1.0 by 1.0, CASING); the
                skylight's bays and ends stand on it
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

BENCH_RISE = 0.3
ARM_RISE = 0.18
BATTEN_DOWN = 0.14
CLEAT_OUT = 0.05
CASING = 0.5


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=2):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def side_x(outline, depth, at=0.0):
    """An outline of (y, z) points drawn out along X, depth long, centred on X = at."""
    bm = bmesh.new()
    near = [bm.verts.new((at - depth / 2, y, z)) for y, z in outline]
    far = [bm.verts.new((at + depth / 2, y, z)) for y, z in outline]
    bm.faces.new(near)
    bm.faces.new(list(reversed(far)))
    count = len(outline)
    for index in range(count):
        after = (index + 1) % count
        bm.faces.new((near[index], near[after], far[after], far[index]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def skylight_bay(at):
    owner = part("skylight_bay", at)
    l, d, h = 1.0, 1.0, 0.6
    wood, brass, dark = [], [], []
    lid = 0.07
    frame = 0.06
    coaming_top = h - lid - 0.05
    # The coaming along each side, a moulded capping on it.
    for y in (-1.0, 1.0):
        wood.append(slab(-l / 2, l / 2, min(y * d / 2, y * (d / 2 - 0.06)), max(y * d / 2, y * (d / 2 - 0.06)), 0.0, coaming_top + 0.03, 0.004))
    # The lids leaning from the ridge down to the coaming, each a frame round its glass.
    ridge_z = h - 0.012
    eave_z = coaming_top + lid
    for y in (-1.0, 1.0):
        y_in, y_out = y * 0.015, y * d / 2
        def at_y(t):
            return y_in + (y_out - y_in) * t, ridge_z + (eave_z - ridge_z) * t
        for x0, x1 in ((-l / 2, -l / 2 + frame), (l / 2 - frame, l / 2)):
            (ya, za), (yb, zb) = at_y(0.0), at_y(1.0)
            wood.append(side_x([(ya, za - lid), (yb, zb - lid), (yb, zb), (ya, za)], x1 - x0, (x0 + x1) / 2))
        for t0, t1 in ((0.0, frame / (d / 2)), (1.0 - frame / (d / 2), 1.0)):
            (ya, za), (yb, zb) = at_y(t0), at_y(t1)
            wood.append(side_x([(ya, za - lid), (yb, zb - lid), (yb, zb), (ya, za)], l, 0.0))
        (ya, za), (yb, zb) = at_y(frame / (d / 2)), at_y(1.0 - frame / (d / 2))
        dark.append(side_x([(ya, za - 0.03), (yb, zb - 0.03), (yb, zb - 0.012), (ya, za - 0.012)], l - 2 * frame, 0.0))
        brass.append(side_x([(ya, za - 0.012), (yb, zb - 0.012), (yb, zb - 0.004), (ya, za - 0.004)], 0.022, 0.0))
        # The guard rods along it over the glass, on their stanchions.
        for t in (0.35, 0.7):
            ya, za = at_y(t)
            brass.append(move(cylinder(0.008, l - 0.02, 8, "X", 0.0, 0.0), (-l / 2 + 0.01, ya, za + 0.012)))
    brass.append(slab(-l / 2, l / 2, -0.02, 0.02, ridge_z - 0.03, h, 0.004))
    mesh(owner, "Wood", join(*wood), 30.0)
    mesh(owner, "Brass", join(*brass), 30.0)
    mesh(owner, "Dark", join(*dark), 30.0)
    return owner


def skylight_end(at):
    owner = part("skylight_end", at)
    t, d, h = 0.06, 1.0, 0.6
    lid = 0.07
    coaming_top = h - lid - 0.05
    outline = [(-d / 2, 0.0), (d / 2, 0.0), (d / 2, coaming_top + lid), (0.015, h), (-0.015, h), (-d / 2, coaming_top + lid)]
    mesh(owner, "Wood", side_x(outline, t), 30.0)
    return owner


def locker_bay(at):
    owner = part("locker_bay", at)
    l, d, h = 0.9, 0.5, 0.45
    lid = 0.04
    wood, brass = [], []
    front = -d / 2 + 0.014
    wood.append(slab(-l / 2, l / 2, front, d / 2, 0.0, h - lid))
    # The panel in its front: a frame of rails round a sunk panel.
    rail = 0.05
    wood.append(slab(-l / 2 + rail, l / 2 - rail, front - 0.008, front, rail, h - lid - rail, 0.003))
    wood.append(slab(-l / 2 + rail + 0.03, l / 2 - rail - 0.03, front - 0.014, front - 0.008, rail + 0.03, h - lid - rail - 0.03, 0.004))
    wood.append(slab(-l / 2, l / 2, front - 0.01, front, 0.0, 0.04, 0.003))
    # The lid's slats across it, over the front a little.
    slats = 4
    for k in range(slats):
        y0 = -d / 2 + d * k / slats + 0.006
        y1 = -d / 2 + d * (k + 1) / slats - 0.006
        wood.append(slab(-l / 2, l / 2, y0, y1, h - lid, h, 0.006))
    for x in (-0.3, 0.3):
        brass.append(slab(x - 0.05, x + 0.05, d / 2 - 0.05, d / 2, h - 0.006, h, 0.002))
    mesh(owner, "Wood", join(*wood), 30.0)
    mesh(owner, "Brass", join(*brass), 30.0)
    return owner


def deck_bench(at):
    owner = part("deck_bench", at)
    l, d, h = 1.8, 0.55, 0.45
    wood, iron = [], []
    # The cast-iron ends: a leg front and back, the arm over them, the back's standard.
    for x in (-l / 2 + 0.04, l / 2 - 0.04):
        end = [tube([(x, -d / 2 + 0.05, 0.0), (x, -d / 2 + 0.07, h - 0.04)], 0.022, 8),
               tube([(x, d / 2 - 0.05, 0.0), (x, d / 2 - 0.12, h - 0.04)], 0.022, 8),
               tube([(x, -d / 2 + 0.07, h - 0.04), (x, d / 2 - 0.12, h - 0.04)], 0.02, 8),
               tube([(x, d / 2 - 0.12, h - 0.04), (x, d / 2 - 0.03, h + BENCH_RISE)], 0.02, 8),
               tube([(x, -d / 2 + 0.05, h - 0.04), (x, -d / 2 + 0.03, h + ARM_RISE - 0.03), (x, d / 2 - 0.09, h + ARM_RISE - 0.02)], 0.018, 8),
               slab(x - 0.025, x + 0.025, -d / 2 + 0.01, -d / 2 + 0.09, 0.0, 0.015, 0.004),
               slab(x - 0.025, x + 0.025, d / 2 - 0.09, d / 2 - 0.01, 0.0, 0.015, 0.004)]
        iron += end
        wood.append(slab(x - 0.035, x + 0.035, -d / 2 + 0.02, d / 2 - 0.08, h + ARM_RISE - 0.03, h + ARM_RISE, 0.008))
    # The seat's slats along it, the back's slats leaning back.
    for k in range(5):
        y0 = -d / 2 + 0.02 + k * 0.088
        wood.append(slab(-l / 2 + 0.01, l / 2 - 0.01, y0, y0 + 0.075, h - 0.035, h, 0.006))
    for k in range(3):
        t = 0.25 + k * 0.28
        y = d / 2 - 0.12 + 0.09 * t
        z = h + BENCH_RISE * t
        bm = slab(-l / 2 + 0.01, l / 2 - 0.01, -0.012, 0.012, -0.04, 0.04, 0.005)
        move(bm, matrix=Matrix.Translation((0.0, y, z)) @ Matrix.Rotation(-0.29, 4, "X"))
        wood.append(bm)
    mesh(owner, "Wood", join(*wood), 30.0)
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def hatch_cover(at):
    owner = part("hatch_cover", at)
    l, d, h = 2.0, 2.0, 0.6
    iron, canvas = [], []
    crown = 0.04
    bar = 0.012
    skirt = 0.006
    cx, cy = l / 2 - skirt - bar, d / 2 - skirt - bar
    # The coaming: plate round the hatch, a flange at its foot.
    iron.append(slab(-cx, cx, -cy, cy, 0.0, h - BATTEN_DOWN - 0.02))
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, 0.0, 0.03, 0.004))
    # The tarpaulin over the boards' crown, down the coaming to the battens.
    grid = 16
    bm = bmesh.new()
    rows = []
    for i in range(grid + 1):
        row = []
        for j in range(grid + 1):
            u, v = -1.0 + 2.0 * i / grid, -1.0 + 2.0 * j / grid
            z = h - crown + crown * (1.0 - u * u) * 0.35 + crown * (1.0 - v * v) * 0.65
            row.append(bm.verts.new((u * (cx + skirt * 0.5), v * (cy + skirt * 0.5), z)))
        rows.append(row)
    for i in range(grid):
        for j in range(grid):
            bm.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1]))
    canvas.append(bm)
    for x0, x1, y0, y1 in ((-cx, cx, -cy - skirt, -cy), (-cx, cx, cy, cy + skirt),
                           (-cx - skirt, -cx, -cy, cy), (cx, cx + skirt, -cy, cy)):
        canvas.append(slab(x0, x1, y0, y1, h - BATTEN_DOWN - 0.04, h - crown + 0.003))
    # The battens round it over the tarpaulin's skirt.
    for x0, x1, y0, y1 in ((-cx, cx, -d / 2, -cy - skirt), (-cx, cx, cy + skirt, d / 2),
                           (-l / 2, -cx - skirt, -cy, cy), (cx + skirt, l / 2, -cy, cy)):
        iron.append(slab(x0, x1, y0, y1, h - BATTEN_DOWN - 0.035, h - BATTEN_DOWN + 0.025, 0.003))
    # A ridge over each board's seam under the tarpaulin, across the hatch.
    for k in range(1, 4):
        x = -l / 2 + l * k / 4
        canvas.append(slab(x - 0.02, x + 0.02, -cy + 0.02, cy - 0.02, h - crown, h - 0.004, 0.012))
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Canvas", join(*canvas), 50.0)
    return owner


def hatch_cleat(at):
    owner = part("hatch_cleat", at)
    iron = []
    out = CLEAT_OUT
    # The cleat: a bracket riveted to the face, its jaw over the batten; the wedge driven in.
    iron.append(slab(-0.04, 0.04, -0.012, 0.0, -0.05, 0.08, 0.003))
    iron.append(side_x([(0.0, 0.07), (-out, 0.07), (-out, 0.0), (-out + 0.012, 0.0), (-out + 0.012, 0.058), (0.0, 0.058)], 0.06))
    iron.append(side_x([(-0.024, 0.0), (-out + 0.012, 0.0), (-out + 0.012, 0.058), (-0.024, 0.03)], 0.05))
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def towing_post(at):
    owner = part("towing_post", at)
    l, d, h = 0.6, 0.6, 1.0
    iron, bright = [], []
    # The post: a flanged foot bolted down, a round column, a cast head.
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, 0.0, 0.03, 0.006))
    for x in (-0.24, 0.24):
        for y in (-0.24, 0.24):
            iron.append(move(hexagon(0.04, 0.025, "Z", 0.03), (x, y, 0.0)))
    iron.append(lathe([(0.24, 0.03), (0.2, 0.08), (0.165, 0.12), (0.15, 0.66), (0.17, 0.7), (0.0, 0.7)], 32))
    iron.append(cylinder(0.2, 0.08, 32, "Z", 0.01, 0.7))
    pivot_z = 0.86
    # The cheeks the hook's pin rides in, over the head.
    for y in (-0.065, 0.065):
        iron.append(slab(-0.1, 0.12, y - 0.018, y + 0.018, 0.78, 0.94, 0.006))
    bright.append(move(cylinder(0.022, 0.2, 12, "Y", 0.0, 0.0), (-0.06, -0.1, pivot_z)))
    # The spring: a coil between two plates forward of the pin, its rod through it to the hook's shank.
    for x in (0.04, 0.27):
        iron.append(move(cylinder(0.1, 0.025, 24, "X", 0.004), (x - 0.0125, 0.0, pivot_z)))
    coil = []
    turns, steps = 6, 96
    for k in range(steps + 1):
        t = k / steps
        a = 2 * math.pi * turns * t
        coil.append((0.06 + 0.2 * t, 0.075 * math.cos(a), pivot_z + 0.075 * math.sin(a)))
    iron.append(tube(coil, 0.012, 6))
    bright.append(move(cylinder(0.02, 0.3, 10, "X"), (-0.04, 0.0, pivot_z)))
    # The hook: its shank out aft from the pin, bent down and up to its point, a keeper over its mouth.
    hook = [(-0.04, 0.0, pivot_z)]
    for k in range(9):
        a = -math.pi * k / 8
        hook.append((-0.19 + 0.07 * math.cos(a), 0.0, pivot_z + 0.07 * math.sin(a)))
    hook.append((-0.26, 0.0, pivot_z + 0.04))
    iron.append(tube(hook, 0.03, 10))
    tip = hook[-1]
    iron.append(move(lathe([(0.0, 0.0), (0.034, 0.0), (0.03, 0.025), (0.0, 0.04)], 12), (tip[0], 0.0, tip[2])))
    bright.append(tube([(-0.08, 0.0, pivot_z + 0.06), (tip[0] + 0.02, 0.0, tip[2] + 0.05)], 0.008, 6))
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Bright", join(*bright), 40.0)
    return owner


def skylight_casing(at):
    owner = part("skylight_casing", at)
    l, d, h = 1.0, 1.0, CASING
    white, iron = [], []
    # The casing's plating, a bay of it: a butt strap at its after end, rivets along it, a capping at its top.
    white.append(slab(-l / 2, l / 2, -d / 2 + 0.012, d / 2 - 0.012, 0.0, h - 0.03))
    white.append(slab(-l / 2, l / 2, -d / 2, d / 2, h - 0.03, h, 0.006))
    for y in (-1.0, 1.0):
        face = y * (d / 2 - 0.012)
        white.append(slab(-l / 2, -l / 2 + 0.07, min(face, face + y * 0.008), max(face, face + y * 0.008), 0.0, h - 0.03, 0.002))
        for z in (0.06, h / 2, h - 0.08):
            white.append(rivet((-l / 2 + 0.035, face + y * 0.008, z), 0.008, "Y" if y > 0 else "-Y"))
        for k in range(8):
            white.append(rivet((-l / 2 + 0.1 + k * 0.11, face, h - 0.06), 0.007, "Y" if y > 0 else "-Y"))
    # The angle bar it stands on, along the deck.
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, 0.0, 0.04))
    mesh(owner, "White", join(*white), 35.0)
    mesh(owner, "Iron", join(*iron), 35.0)
    return owner


clear()
stage()
bay = skylight_bay((0.0, 0.0, 0.0))
preview(bay, Matrix.Translation((1.0, 0.0, 0.0)))
skylight_end((-0.53, 0.0, 0.0))
locker = locker_bay((3.0, 0.0, 0.0))
preview(locker, Matrix.Translation((3.9, 0.0, 0.0)))
deck_bench((6.0, 0.0, 0.0))
hatch_cover((9.0, 0.0, 0.0))
hatch_cleat((9.0, -1.0, 0.6 - BATTEN_DOWN))
towing_post((12.0, 0.0, 0.0))
casing = skylight_casing((0.0, 3.0, 0.0))
preview(casing, Matrix.Translation((1.0, 3.0, 0.0)))
preview(bay, Matrix.Translation((0.0, 3.0, CASING)), "preview raised")
preview(bay, Matrix.Translation((1.0, 3.0, CASING)), "preview raised")
print(triangles())
