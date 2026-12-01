"""The furniture of her rooms, built in the live Blender: exec this file there (it reads kit.py beside it).

Each part dresses one low box of her data that stands on a room's floor (Assets/Game/
RoomFurniture.cs says which box is what): the game sets it down on the box's foot, scaled
along each axis to the box, so its sides stand where the box's do and its top is the box's
(Assets/Game/FurnitureFittings.cs). A part is made to the size most of her boxes of its kind
have, given beside it here (L along X, D along Y, H up Z), its pivot on the floor under the
middle of its footprint; a part with a front faces -Y. The upholstered seats are the one
exception to the box's top: their arms and backs stand over the seat, under a step, as the
Godot game's (FurnitureDressing).

  table_cloth   a table's white cloth, hanging in folds to HEM over the floor, open beneath (0.8 by
                0.8, 0.72)
  table_board   a bare table's top, a board of scrubbed deal (0.8 by 0.8, 0.045 thick under 0.72)
  table_leg     one of its legs under the hem, a turned foot HEM tall; set at its corners and
                along a long one
  card_table    a smoking room's card table: green baize let into a mahogany top (0.9 by 0.9, 0.75)
  writing_desk  a reading room's pedestal desk, leather let into its top, its drawers to -Y
                (1.2 by 0.65, 0.76)
  mess_table    a crew's or third class's mess table of scrubbed deal on trestles, a bench
                along each long side under its board (4.0 by 1.0, 0.75)
  bench_seat    a metre of a slatted bench's seat (1.0 by 0.5, 0.45); drawn out to its length
  bench_end     a bench's cast-iron standard (0.06 by 0.5, to under the seat); at its ends
                and every BENCH_SPAN along it
  settee        a settee in its room's covering, arms and back over its seat (2.0 by 0.8, 0.45)
  armchair      an armchair the same (0.8 by 0.8, 0.45)
  counter_bay   a metre of a panelled counter under a teak top (1.0 by 0.7, 1.0); a counter
                is so many bays
  range_bay     a galley range's oven bay: an iron body under its plate, a hot plate on it,
                an oven door on each long face (1.2 by 1.2, 0.9); a range is so many bays
  stores_crate  a stowed crate of a working space's stores (0.7 by 0.7, 0.6); a stack is
                crates across and one on another
  apparatus     a gymnasium's apparatus: a cased body under a leather top, a brass plate on
                each long side (1.5 by 0.7, 1.0)
  berth         a crew's or a passenger's berth: a wooden cot, its mattress made up, a
                blanket and a pillow (1.9 by 0.7, 0.44)
"""

import math
import os

import bmesh
import bpy

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

HEM = 0.15


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=2):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def ring(outer_x, outer_y, inner_x, inner_y, z0, z1):
    """A rectangular frame round a middle: four slabs."""
    return join(
        slab(-outer_x, outer_x, -outer_y, -inner_y, z0, z1),
        slab(-outer_x, outer_x, inner_y, outer_y, z0, z1),
        slab(-outer_x, -inner_x, -inner_y, inner_y, z0, z1),
        slab(inner_x, outer_x, -inner_y, inner_y, z0, z1))


def side_prism(outline, thick):
    """An outline of (y, z) points drawn out across X, thick, centred on X = 0."""
    bm = bmesh.new()
    near = [bm.verts.new((-thick / 2, y, z)) for y, z in outline]
    far = [bm.verts.new((thick / 2, y, z)) for y, z in outline]
    bm.faces.new(near)
    bm.faces.new(list(reversed(far)))
    count = len(outline)
    for index in range(count):
        after = (index + 1) % count
        bm.faces.new((near[index], near[after], far[after], far[index]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def turned_foot(height, radius, segments=12):
    return lathe([(0.0, 0.0), (radius * 0.75, 0.0), (radius, height * 0.2), (radius * 0.8, height * 0.45),
                  (radius * 1.05, height * 0.8), (radius * 0.9, height), (0.0, height)], segments)


def cloth_outline(half, corner, folds, depth, steps=6):
    """The plan of a cloth's fall round a square table, a point list round it: straight sides
    with rounded corners, each side drawn in so deep a run of folds (never out past half)."""
    points = []
    straight = 2.0 * (half - corner)
    for side in range(4):
        turn = side * math.pi / 2.0
        cos_t, sin_t = math.cos(turn), math.sin(turn)
        # Along this side, from one corner's end to the next corner's start.
        count = folds * 4
        for index in range(count):
            t = index / count
            along = -straight / 2.0 + straight * t
            drawn = depth * (0.5 - 0.5 * math.cos(2.0 * math.pi * folds * t))
            x, y = along, -half + drawn
            points.append((x * cos_t - y * sin_t, x * sin_t + y * cos_t))
        # Its corner, a quarter round.
        for index in range(steps):
            angle = -math.pi / 2.0 + (math.pi / 2.0) * index / steps
            x = (half - corner) + corner * math.cos(angle)
            y = -(half - corner) + corner * math.sin(angle)
            points.append((x * cos_t - y * sin_t, x * sin_t + y * cos_t))
    return points


def table_cloth(at):
    """A white cloth over a table's top, hanging in folds to HEM, open beneath: a thin skin, so the
    legs show under its hem and its fall reads as cloth, not a block."""
    owner = part("table_cloth", at)
    half, corner, thick, folds = 0.4, 0.03, 0.004, 5
    bm = bmesh.new()
    # Rings down the fall: z, how deep its folds are drawn there, how far in the ring stands.
    heights = [(0.72, 0.0, 0.006), (0.714, 0.0, 0.0), (0.68, 0.003, 0.0), (0.56, 0.008, 0.0), (0.4, 0.012, 0.0), (HEM, 0.014, 0.0)]
    outer = []
    for z, depth, inset in heights:
        outer.append([bm.verts.new((x, y, z)) for x, y in cloth_outline(half - inset, corner, folds, depth)])
    inner = []
    for z, depth, inset in reversed(heights[1:]):
        top = min(z, 0.714 - thick)
        inner.append([bm.verts.new((x, y, top)) for x, y in cloth_outline(half - thick, corner - thick, folds, depth)])
    rings = outer + inner
    count = len(rings[0])
    for upper, lower in zip(rings, rings[1:]):
        for index in range(count):
            after = (index + 1) % count
            bm.faces.new((upper[index], upper[after], lower[after], lower[index]))
    bm.faces.new(outer[0])
    bm.faces.new(list(reversed(inner[-1])))
    bmesh.ops.triangulate(bm, faces=[face for face in bm.faces if len(face.verts) > 4])
    mesh(owner, "Linen", bm, 50.0)
    return owner


def table_board(at):
    """A bare table's top: a board of scrubbed deal, 0.045 thick under 0.72."""
    owner = part("table_board", at)
    mesh(owner, "Tread", slab(-0.4, 0.4, -0.4, 0.4, 0.675, 0.72, 0.006, 2), 40.0)
    return owner


def table_leg(at):
    owner = part("table_leg", at)
    mesh(owner, "Wood", turned_foot(HEM + 0.01, 0.028), 50.0)
    return owner


def card_table(at):
    owner = part("card_table", at)
    top = join(ring(0.45, 0.45, 0.39, 0.39, 0.715, 0.75), slab(-0.39, 0.39, -0.39, 0.39, 0.715, 0.742))
    apron = slab(-0.41, 0.41, -0.41, 0.41, 0.6, 0.715)
    legs = [slab(x - 0.024, x + 0.024, y - 0.024, y + 0.024, 0.0, 0.6) for x in (-0.38, 0.38) for y in (-0.38, 0.38)]
    mesh(owner, "Wood", join(top, apron, *legs), 40.0)
    mesh(owner, "Baize", slab(-0.39, 0.39, -0.39, 0.39, 0.742, 0.747), 40.0)
    return owner


def writing_desk(at):
    owner = part("writing_desk", at)
    top = join(ring(0.6, 0.325, 0.54, 0.265, 0.725, 0.76), slab(-0.54, 0.54, -0.265, 0.265, 0.725, 0.752))
    pedestals = [slab(sign * 0.18, sign * 0.58, -0.3, 0.3, 0.04, 0.725) for sign in (-1, 1)]
    plinths = [slab(sign * 0.2, sign * 0.56, -0.28, 0.28, 0.0, 0.04) for sign in (-1, 1)]
    back = slab(-0.18, 0.18, 0.26, 0.28, 0.3, 0.725)
    middle = slab(-0.18, 0.18, -0.3, 0.3, 0.62, 0.725)
    fronts = []
    knobs = []
    for sign in (-1, 1):
        x = sign * 0.38
        for z0, z1 in ((0.07, 0.3), (0.32, 0.5), (0.52, 0.7)):
            fronts.append(slab(x - 0.18, x + 0.18, -0.312, -0.3, z0 + 0.01, z1 - 0.01, 0.003, 1))
            knobs.append(move(cylinder(0.012, 0.012, 10, "-Y"), (x, -0.312, (z0 + z1) / 2)))
    fronts.append(slab(-0.16, 0.16, -0.312, -0.3, 0.635, 0.71, 0.003, 1))
    knobs.append(move(cylinder(0.012, 0.012, 10, "-Y"), (0.0, -0.312, 0.672)))
    mesh(owner, "Wood", join(top, *pedestals, *plinths, back, middle, *fronts), 40.0)
    mesh(owner, "Leather", slab(-0.54, 0.54, -0.265, 0.265, 0.752, 0.756), 40.0)
    mesh(owner, "Brass", join(*knobs), 50.0)
    return owner


def mess_table(at):
    owner = part("mess_table", at)
    board = slab(-2.0, 2.0, -0.5, 0.5, 0.70, 0.75, 0.006, 1)
    seats = [slab(-2.0, 2.0, sign * 0.22, sign * 0.5, 0.41, 0.45, 0.005, 1) for sign in (-1, 1)]
    apron = slab(-1.965, 1.965, -0.2, 0.2, 0.53, 0.70)
    frame = []
    for x in (-1.93, 0.0, 1.93):
        frame.append(slab(x - 0.015, x + 0.015, -0.2, 0.2, 0.0, 0.53))
        frame.append(slab(x - 0.06, x + 0.06, -0.22, 0.22, 0.0, 0.04))
        for sign in (-1, 1):
            frame.append(slab(x - 0.025, x + 0.025, sign * 0.33, sign * 0.38, 0.0, 0.41))
            frame.append(slab(x - 0.025, x + 0.025, sign * 0.22, sign * 0.5, 0.36, 0.41))
    for sign in (-1, 1):
        frame.append(slab(-1.975, 1.975, sign * 0.33, sign * 0.38, 0.33, 0.41))
    frame.append(slab(-1.95, 1.95, -0.02, 0.02, 0.12, 0.18))
    mesh(owner, "Tread", join(board, *seats), 40.0)
    mesh(owner, "Wood", join(apron, *frame), 40.0)
    return owner


def bench_seat(at):
    owner = part("bench_seat", at)
    slats = []
    gap = (0.5 - 4 * 0.1) / 3
    for index in range(4):
        y0 = -0.25 + index * (0.1 + gap)
        slats.append(slab(-0.5, 0.5, y0, y0 + 0.1, 0.41, 0.45, 0.006, 1))
    rails = [slab(-0.5, 0.5, sign * 0.2 - 0.02, sign * 0.2 + 0.02, 0.36, 0.41) for sign in (-1, 1)]
    mesh(owner, "Wood", join(*slats), 40.0)
    mesh(owner, "Iron", join(*rails), 40.0)
    return owner


def bench_end(at):
    owner = part("bench_end", at)
    outline = [(-0.25, 0.0), (-0.17, 0.0), (-0.05, 0.28), (0.05, 0.28), (0.17, 0.0), (0.25, 0.0),
               (0.12, 0.33), (0.24, 0.37), (0.24, 0.41), (-0.24, 0.41), (-0.24, 0.37), (-0.12, 0.33)]
    mesh(owner, "Iron", side_prism(outline, 0.05), 30.0)
    return owner


def upholstered(name, length, arm):
    """A seat LENGTH long, 0.8 deep, its seat's top at 0.45, arms ARM wide to 0.62, its back to 0.78."""
    owner = part(name, (0.0, 0.0, 0.0))
    half = length / 2
    inner = half - arm
    feet = [move(turned_foot(0.09, 0.03), (sign_x * (half - 0.06), sign_y * 0.33, 0.0))
            for sign_x in (-1, 1) for sign_y in (-1, 1)]
    rail = slab(-half + 0.01, half - 0.01, -0.39, 0.39, 0.08, 0.2, 0.01, 1)
    body = slab(-inner, inner, -0.38, 0.22, 0.2, 0.38, 0.02, 1)
    count = 3 if length > 1.2 else 1
    wide = 2 * inner / count
    cushions = [slab(-inner + index * wide + 0.005, -inner + (index + 1) * wide - 0.005, -0.4, 0.22, 0.37, 0.45, 0.03, 2)
                for index in range(count)]
    # The back's top and the arms rolled over, as a 1912 saloon's upholstery is.
    back = slab(-half, half, 0.2, 0.4, 0.2, 0.69, 0.02, 1)
    roll = move(cylinder(0.1, 2 * half, 16, "X"), (-half, 0.3, 0.68))
    arms = []
    for sign in (-1, 1):
        middle = sign * (half - arm / 2)
        arms.append(slab(middle - arm / 2, middle + arm / 2, -0.38, 0.22, 0.2, 0.55, 0.015, 1))
        arms.append(move(cylinder(arm / 2, 0.62, 14, "Y"), (middle, -0.4, 0.62 - arm / 2)))
    mesh(owner, "Upholstery", join(body, *cushions, back, roll, *arms), 35.0)
    mesh(owner, "Wood", join(rail, *feet), 40.0)
    return owner


def settee(at):
    owner = upholstered("settee", 2.0, 0.15)
    owner.location = at
    return owner


def armchair(at):
    owner = upholstered("armchair", 0.8, 0.13)
    owner.location = at
    return owner


def counter_bay(at):
    owner = part("counter_bay", at)
    top = slab(-0.5, 0.5, -0.35, 0.35, 0.96, 1.0, 0.006, 1)
    carcass = slab(-0.5, 0.5, -0.33, 0.33, 0.08, 0.96)
    plinth = slab(-0.5, 0.5, -0.31, 0.31, 0.0, 0.08)
    panels = [slab(-0.4, 0.4, sign * 0.33, sign * 0.342, 0.2, 0.86, 0.006, 1) for sign in (-1, 1)]
    mesh(owner, "Wood", join(top, carcass, plinth, *panels), 40.0)
    return owner


def range_bay(at):
    owner = part("range_bay", at)
    body = slab(-0.6, 0.6, -0.58, 0.58, 0.1, 0.86)
    plinth = slab(-0.6, 0.6, -0.55, 0.55, 0.0, 0.1)
    plate = slab(-0.6, 0.6, -0.6, 0.6, 0.86, 0.89, 0.004, 1)
    hobs = [move(cylinder(0.16, 0.01, 20, "Z", 0.002), (0.0, sign * 0.25, 0.89)) for sign in (-1, 1)]
    doors = [slab(-0.25, 0.25, sign * 0.58, sign * 0.592, 0.3, 0.66, 0.005, 1) for sign in (-1, 1)]
    handles = [move(cylinder(0.008, 0.36, 8, "X"), (-0.18, sign * 0.59, 0.62)) for sign in (-1, 1)]
    mesh(owner, "Iron", join(body, plinth, *hobs), 40.0)
    mesh(owner, "Plate", join(plate, *doors), 40.0)
    mesh(owner, "Brass", join(*handles), 50.0)
    return owner


def stores_crate(at):
    owner = part("stores_crate", at)
    body = slab(-0.33, 0.33, -0.33, 0.33, 0.0, 0.6)
    battens = []
    for x in (-1, 1):
        for y in (-1, 1):
            battens.append(slab(x * 0.35 - x * 0.05, x * 0.35, y * 0.35 - y * 0.05, y * 0.35, 0.0, 0.6, 0.004, 1))
    for z0, z1 in ((0.0, 0.06), (0.54, 0.6)):
        battens.append(slab(-0.35, 0.35, -0.35, -0.33, z0, z1))
        battens.append(slab(-0.35, 0.35, 0.33, 0.35, z0, z1))
        battens.append(slab(-0.35, -0.33, -0.33, 0.33, z0, z1))
        battens.append(slab(0.33, 0.35, -0.33, 0.33, z0, z1))
    mesh(owner, "Tread", join(body, *battens), 40.0)
    return owner


def apparatus(at):
    owner = part("apparatus", at)
    body = slab(-0.72, 0.72, -0.32, 0.32, 0.06, 0.92, 0.01, 1)
    plinth = slab(-0.75, 0.75, -0.35, 0.35, 0.0, 0.06, 0.004, 1)
    pad = slab(-0.75, 0.75, -0.35, 0.35, 0.92, 1.0, 0.025, 3)
    plates = [slab(-0.2, 0.2, sign * 0.32, sign * 0.33, 0.43, 0.55) for sign in (-1, 1)]
    mesh(owner, "Iron", join(body, plinth), 40.0)
    mesh(owner, "Leather", pad, 35.0)
    mesh(owner, "Brass", join(*plates), 40.0)
    return owner


def berth(at):
    owner = part("berth", at)
    sides = [slab(-0.91, 0.91, sign * 0.35 - sign * 0.03, sign * 0.35, 0.06, 0.3, 0.004, 1) for sign in (-1, 1)]
    ends = [slab(sign * 0.95 - sign * 0.04, sign * 0.95, -0.35, 0.35, 0.0, 0.44, 0.006, 1) for sign in (-1, 1)]
    bottom = slab(-0.91, 0.91, -0.32, 0.32, 0.2, 0.24)
    kick = slab(-0.91, 0.91, -0.33, -0.31, 0.0, 0.06)
    mattress = slab(-0.91, 0.91, -0.32, 0.32, 0.24, 0.37, 0.025, 1)
    blanket = slab(-0.905, 0.45, -0.335, 0.335, 0.3, 0.39, 0.02, 1)
    pillow = slab(0.55, 0.88, -0.24, 0.24, 0.36, 0.44, 0.035, 2)
    mesh(owner, "Wood", join(*sides, *ends, bottom, kick), 40.0)
    mesh(owner, "Linen", join(mattress, pillow), 35.0)
    mesh(owner, "Canvas", blanket, 35.0)
    return owner


clear()
stage()
makers = (table_cloth, table_board, table_leg, card_table, writing_desk, mess_table, bench_seat, bench_end,
          settee, armchair, counter_bay, range_bay, stores_crate, apparatus, berth)
spots = [(0, 0), (1, 0), (2, 0), (3.5, 0), (7, 0), (0, 2.5), (1.2, 2.5), (3, 2.5), (5.5, 2.5),
         (0, 5), (1.8, 5), (3.6, 5), (5.2, 5), (7.5, 5), (9.5, 0)]
assert len(spots) == len(makers)
for make, (x, y) in zip(makers, spots):
    make((x, y, 0.0))
print(triangles())
