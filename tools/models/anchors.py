"""Her bower anchors, built in the live Blender: exec this file there (it reads kit.py beside it).

stowed_anchor — a stockless anchor of 1912 housed in its hawse: the hawse pipe's lip round a
dark hole in her plating, and drawn up out of it the anchor's shank, lying against her side,
its crown and the two flukes either side of it at its foot. Made for the steamer's (the Godot
game's ShipHull: SHANK 1.0 long, ARMS 0.75 across, the hawse HAWSE_RADIUS 0.16 round, the
anchor ANCHOR_OFF 0.06 off her plating); the game sets it down scaled to her draft
(BowGear). Its pivot is the hawse's centre on her plating; it stands out of her toward -Y,
the way a part stands out of a wall, and hangs down -Z.
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

SHANK = 1.0
ARMS = 0.75
HAWSE = 0.16
OFF = 0.06
LIP = 0.035


def box(centre, size):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.translate(bm, vec=centre, verts=bm.verts)
    return bm


def fluke(end):
    """A fluke: a broad, pointed palm rising from the crown's end, turned up toward the shank."""
    bm = bmesh.new()
    x0 = end * ARMS * 0.42
    base = -SHANK - 0.02
    points = [(0.0, 0.0), (0.11, 0.06), (0.12, 0.2), (0.0, 0.36), (-0.12, 0.2), (-0.11, 0.06)]
    front = [bm.verts.new((x0 + px * 0.9, -OFF - 0.045, base + pz)) for px, pz in points]
    back = [bm.verts.new((x0 + px * 0.9, -OFF + 0.03, base + pz)) for px, pz in points]
    bm.faces.new(front)
    bm.faces.new(list(reversed(back)))
    n = len(points)
    for k in range(n):
        bm.faces.new((front[k], back[k], back[(k + 1) % n], front[(k + 1) % n]))
    # Lean the palm in toward the shank and out from her side a little.
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(x0, -OFF, base),
                     matrix=Matrix.Rotation(-end * 0.35, 3, "Y") @ Matrix.Rotation(-0.15, 3, "X"))
    return bm


def stowed_anchor(at):
    owner = part("stowed_anchor", at)
    # The hawse: its pipe's lip, a rolled ring proud of her plating, and the dark hole.
    lip = tube([Vector((HAWSE * math.cos(a), -0.012, HAWSE * math.sin(a))) for a in (2.0 * math.pi * k / 32 for k in range(32))],
               LIP, 10, closed=True)
    hole = cylinder(HAWSE, 0.01, 32, "Y", 0.0)
    bmesh.ops.translate(hole, vec=(0.0, -0.002, 0.0), verts=hole.verts)
    # The shank: from in the hawse down along her side to the crown, square and tapering.
    shank = bmesh.new()
    rings = []
    for z, half in ((0.0, 0.055), (-SHANK * 0.5, 0.05), (-SHANK, 0.065)):
        rings.append([shank.verts.new((sx * half, -OFF + sy * half, z)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    for low, high in zip(rings, rings[1:]):
        for k in range(4):
            shank.faces.new((low[k], low[(k + 1) % 4], high[(k + 1) % 4], high[k]))
    shank.faces.new(rings[0])
    shank.faces.new(list(reversed(rings[-1])))
    # The crown: a block across the shank's foot, rounded a little at its ends.
    crown = box((0.0, -OFF, -SHANK - 0.02), (ARMS * 0.85, 0.12, 0.16))
    # The shackle over the shank's head, just showing out of the hawse.
    shackle = tube([Vector((0.06 * math.cos(a), -OFF - 0.0, -0.02 + 0.08 * math.sin(a))) for a in (math.pi * k / 12 for k in range(13))],
                   0.018, 8, closed=False)
    mesh(owner, "Iron", join(lip, shank, crown, shackle, fluke(-1.0), fluke(1.0)), 35.0)
    mesh(owner, "Dark", hole, 35.0)
    return owner


clear()
stage()
stowed_anchor((0.0, 0.0, 1.5))
print(triangles())
