"""Her boats at their stations, built in the live Blender: exec this file there (it reads kit.py beside it).

stowed_boat — a double-ended wooden lifeboat of 1912 stowed on two chocks under its canvas
cover: a white hull, a varnished gunwale and keel, the cover laced down over the gunwale
and drawn up over a ridge pole. It is made to the box a boat station's blocker has
(STOWED, the Godot game's STOWED_BOAT): LENGTH over its stems, its stem heads TOP over the
deck, BEAM across. Its pivot is on the deck under the middle of its keel; it lies along X.
The game draws a smaller boat — a cutter — scaled to its own box.

boat_davit — a round-bar davit painted white, as her boats hang from: a socket on the deck
at her side, the bar up and curved in over the boat to its head HEAD_IN in and HEAD_UP up,
a block there and its fall down to the boat's hook at FALL_DOWN. Its pivot is on the deck
at the deck's edge; it reaches in toward -Y, the way a part stands out of a wall.
"""

import math
import os

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

# The boat's box: length over its stems, height over the deck of its stem heads, its beam.
LENGTH = 9.0
TOP = 1.5
BEAM = 2.7

# Its keel's height over the deck, on its chocks, and its gunwale's amidships.
KEEL = 0.30
GUNWALE = 1.24

HEAD_IN = 1.8
HEAD_UP = 3.4
FALL_DOWN = 1.5


def half_breadth(u):
    """How far out of her middle line the gunwale is, u from -1 at one stem to 1 at the other."""
    return BEAM * 0.5 * max(0.0, 1.0 - abs(u) ** 2.4) ** 0.55


def sheer(u):
    """The gunwale's height over the deck: rising to the stem heads."""
    return GUNWALE + (TOP - GUNWALE) * abs(u) ** 2.6


def keel(u):
    """The keel's height over the deck: level, and coming up round the forefoot to the stem."""
    rise = max(0.0, (abs(u) - 0.72) / 0.28)
    return KEEL + (TOP - 0.05 - KEEL) * rise ** 2.2


def hull_point(u, v, side):
    """A point of the hull's skin: u along it, v from the keel (0) to the gunwale (1), on a side."""
    x = u * LENGTH * 0.5
    low, high = keel(u), sheer(u)
    y = side * half_breadth(u) * (1.0 - (1.0 - v) ** 2.2) ** 0.5
    z = low + (high - low) * v ** 1.25
    return Vector((x, y, z))


def skin(point, along=56, around=10):
    """A surface over u in -1…1 and v in 0…1, both sides, closed along its middle line."""
    bm = bmesh.new()
    rows = []
    for step in range(along + 1):
        u = -1.0 + 2.0 * step / along
        row = []
        for side in (-1.0, 1.0):
            line = [bm.verts.new(point(u, v / around, side)) for v in range(around + 1)]
            row.append(line)
        rows.append(row)
    for step in range(along):
        for side in (0, 1):
            this, after = rows[step][side], rows[step + 1][side]
            for v in range(around):
                corners = (this[v], this[v + 1], after[v + 1], after[v])
                bm.faces.new(corners if side == 1 else tuple(reversed(corners)))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bm.normal_update()
    # Every face outward: away from the boat's middle, above the keel.
    for face in bm.faces:
        middle = face.calc_center_median()
        if face.normal.dot(Vector((0.0, middle.y, middle.z - (KEEL + 0.4)))) < 0.0:
            face.normal_flip()
    return bm


def cover_point(u, v, side):
    """The canvas over the gunwale: from just outside it (v 0) up to the ridge pole (v 1)."""
    x = u * LENGTH * 0.5
    width = half_breadth(u) + 0.025
    edge = sheer(u) - 0.05
    ridge = max(sheer(u), TOP - 0.02 - 0.03 * (1.0 - abs(u)))
    y = side * width * (1.0 - v) ** 0.9
    lift = 0.06 * math.sin(math.pi * min(v * 3.0, 1.0))
    z = edge + (ridge - edge) * v ** 0.75 + lift
    return Vector((x, y, z))


def slab(outline, x, thick):
    """An outline of (y, z) points across the boat, drawn out thick along X about x."""
    bm = bmesh.new()
    near = [bm.verts.new((x - thick * 0.5, y, z)) for y, z in outline]
    far = [bm.verts.new((x + thick * 0.5, y, z)) for y, z in outline]
    bm.faces.new(near)
    bm.faces.new(list(reversed(far)))
    for index in range(len(outline)):
        after = (index + 1) % len(outline)
        bm.faces.new((near[index], far[index], far[after], near[after]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def stowed_boat(at):
    owner = part("stowed_boat", at)
    hull = skin(hull_point)
    mesh(owner, "White", hull, 50.0)

    # The cover is an open sheet, which kit.mesh's recalculation turns to face down into the
    # boat: turned back up (inward), so it is seen from above, where a hung boat is looked at.
    cover = skin(cover_point, 56, 8)
    mesh(owner, "Canvas", cover, 50.0, inward=True)

    wood = []
    for side in (-1.0, 1.0):
        rail = [hull_point(-0.985 + 1.97 * step / 48, 1.0, side) + Vector((0.0, side * 0.012, -0.03)) for step in range(49)]
        wood.append(tube(rail, 0.035, 8))
        # The boat's bands of planking, a strake's edge each.
        for strake in (0.35, 0.62, 0.84):
            line = [hull_point(-0.94 + 1.88 * step / 40, strake, side) for step in range(41)]
            wood.append(tube([point + (point - Vector((point.x, 0.0, KEEL + 0.4))).normalized() * 0.004 for point in line], 0.012, 6))
    spine = [hull_point(-0.999 + 1.998 * step / 60, 0.0, 1.0) - Vector((0.0, 0.0, 0.025)) for step in range(61)]
    wood.append(tube(spine, 0.045, 8))

    # The chocks it sits on: a block each, hollowed to the hull.
    for x in (-2.6, 2.6):
        u = x / (LENGTH * 0.5)
        outline = [(-0.62, 0.0), (0.62, 0.0), (0.62, 0.42)]
        for step in range(1, 12):
            v = 1.0 - step / 12
            point = hull_point(u, v * 0.5, 1.0)
            outline.append((point.y, point.z - 0.01))
        for step in range(0, 12):
            v = step / 12
            point = hull_point(u, v * 0.5, -1.0)
            outline.append((point.y, point.z - 0.01))
        outline.append((-0.62, 0.42))
        wood.append(slab(outline, x, 0.24))
    mesh(owner, "Wood", join(*wood), 40.0)
    return owner


def boat_davit(at):
    owner = part("boat_davit", at)
    white = []
    # The bar: straight up from its socket, then over in a curve to its head.
    bend = 2.3
    path = [Vector((0.0, 0.0, 0.0)), Vector((0.0, 0.0, bend))]
    for step in range(1, 17):
        t = step / 16
        # A quarter ellipse from the top of the straight to the head.
        angle = t * math.pi * 0.5
        path.append(Vector((0.0, -HEAD_IN * (1.0 - math.cos(angle)), bend + (HEAD_UP + 0.2 - bend) * math.sin(angle))))
    path.append(path[-1] + Vector((0.0, -0.12, -0.06)))
    white.append(tube(path, 0.075, 12))
    white.append(cylinder(0.13, 0.32, 16, "Z", 0.01))
    white.append(cylinder(0.17, 0.04, 16, "Z", 0.006))
    mesh(owner, "White", join(*white), 40.0)

    iron = []
    head = path[-2]
    # The block under the head, hung on a shackle, and the hook block the fall comes down to.
    iron.append(move(cylinder(0.018, 0.12, 8, "Z", 0.0, -0.12), (0.0, -HEAD_IN, head.z - 0.05)))
    iron.append(move(box((0.07, 0.16, 0.22), (0.0, 0.0, 0.0), 0.02), (0.0, -HEAD_IN, head.z - 0.27)))
    iron.append(move(box((0.07, 0.14, 0.18), (0.0, 0.0, 0.0), 0.02), (0.0, -HEAD_IN, FALL_DOWN + 0.17)))
    hook = [Vector((0.0, -HEAD_IN, FALL_DOWN + 0.08))] + arc((0.0, -HEAD_IN + 0.04, FALL_DOWN + 0.02), 0.045, 180, 360, 8, "YZ")
    iron.append(tube(hook, 0.012, 6))
    mesh(owner, "Iron", join(*iron), 40.0)

    # The fall: two parts of manila between the blocks.
    rope = []
    for off in (-0.035, 0.035):
        rope.append(tube([(0.0, -HEAD_IN + off, head.z - 0.37), (0.0, -HEAD_IN + off, FALL_DOWN + 0.26)], 0.011, 6))
    mesh(owner, "Canvas", join(*rope), 40.0)
    return owner


clear()
stage()
stowed_boat((0.0, 0.0, 0.0))
boat_davit((LENGTH * 0.5 - 0.7, HEAD_IN, 0.0))
print(triangles())
