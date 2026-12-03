"""The fittings of her corridors' walls, built in the live Blender: exec this file there (it reads kit.py beside it).

Each part stands flat on a wall of a passage or a first-class corridor (Assets/Game/
CorridorFittings.cs says where, by the Godot game's RoomDressing._passage, Handrail and
_signs): the wall's face is Y = 0 and the part stands out of it toward -Y. Sizes: W across
X, H up Z, D out of the wall.

  handrail          a metre of teak handrail, its middle at the pivot, which stands on the
                    wall's face at the rail's height: RAIL_OUT out of the wall (1.0 wide,
                    0.05 high); drawn out to its run, and leant up a stair
  handrail_bracket  a brass bracket holding the rail off the wall: a rose on the wall, an arm
                    out and up under the rail, its pivot on the wall at the rail's height
  sign_plate        a white enamel plate in a brass rim over a doorway, its pivot at its
                    middle on the wall: made a metre wide and SIGN_HIGH high, drawn out to its
                    letters' width (0.014 out)
  lifebelt          a lifebelt hung flat on a wall, four white bands on its red, its grab
                    line round it, its pivot at its middle on the wall (0.66 across, 0.08 out)
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

RAIL_OUT = 0.065
SIGN_HIGH = 0.15


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=2):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def handrail(at):
    owner = part("handrail", at)
    # A moulded teak rail: rounded over its top, flat under; drawn along X so it stretches clean.
    section = [(-0.0225, -0.025), (0.0225, -0.025), (0.0225, 0.005), (0.018, 0.017), (0.009, 0.024),
               (-0.009, 0.024), (-0.018, 0.017), (-0.0225, 0.005)]
    bm = bmesh.new()
    rings = [[bm.verts.new((x, -RAIL_OUT + y, z)) for y, z in section] for x in (-0.5, 0.5)]
    count = len(section)
    for k in range(count):
        n = (k + 1) % count
        bm.faces.new((rings[0][k], rings[0][n], rings[1][n], rings[1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[1])
    mesh(owner, "Wood", bm, 40.0)
    return owner


def handrail_bracket(at):
    owner = part("handrail_bracket", at)
    rose = cylinder(0.028, 0.008, 12, "-Y", 0.002)
    arm = tube([(0.0, -0.006, -0.07), (0.0, -0.04, -0.07), (0.0, -RAIL_OUT, -0.045), (0.0, -RAIL_OUT, -0.025)], 0.007, 8)
    saddle = slab(-0.02, 0.02, -RAIL_OUT - 0.014, -RAIL_OUT + 0.014, -0.03, -0.024, 0.002, 1)
    move(rose, (0.0, 0.0, -0.07))
    mesh(owner, "Brass", join(rose, arm, saddle), 40.0)
    return owner


def sign_plate(at):
    owner = part("sign_plate", at)
    rim = slab(-0.5, 0.5, -0.01, 0.0, -SIGN_HIGH / 2, SIGN_HIGH / 2, 0.003, 1)
    enamel = slab(-0.488, 0.488, -0.014, -0.01, -SIGN_HIGH / 2 + 0.012, SIGN_HIGH / 2 - 0.012, 0.002, 1)
    mesh(owner, "Brass", rim, 35.0)
    mesh(owner, "White", enamel, 35.0)
    return owner


def lifebelt(at):
    owner = part("lifebelt", at)
    outer, inner, depth = 0.33, 0.2, 0.075
    centre = (outer + inner) / 2
    tube_r = (outer - inner) / 2
    reds, whites = [], []
    steps = 32
    for k in range(steps):
        a0 = 2 * math.pi * k / steps
        a1 = 2 * math.pi * (k + 1) / steps
        pts = [(centre * math.cos(a), -depth / 2, centre * math.sin(a)) for a in (a0, a1)]
        # Each piece's ends meet the next's: capped, they were faces drawn inside the belt.
        piece = tube(pts, tube_r, 12, caps=False)
        bmesh.ops.scale(piece, vec=(1.0, depth / 2 / tube_r, 1.0), verts=piece.verts, space=Matrix.Translation((0.0, depth / 2, 0.0)))
        band = (k % 8) in (0, 1)
        (whites if band else reds).append(piece)
    line = tube([(outer * 1.02 * math.cos(2 * math.pi * k / 32), -depth / 2, outer * 1.02 * math.sin(2 * math.pi * k / 32)) for k in range(32)],
                0.006, 6, closed=True)
    mesh(owner, "Signal", join(*reds), 50.0)
    mesh(owner, "White", join(*whites), 50.0)
    mesh(owner, "Canvas", line, 50.0)
    return owner


clear()
stage()
holder = part("preview wall", (0.0, 0.0, 0.0))
backdrop = slab(-1.0, 4.0, 0.0, 0.05, 0.0, 2.4)
data = bpy.data.meshes.new("preview wall")
backdrop.to_mesh(data)
backdrop.free()
shown = bpy.data.objects.new("preview wall.White", data)
shown.data.materials.append(finish("White"))
bpy.context.scene.collection.objects.link(shown)
shown.parent = holder
rail = handrail((0.5, 0.0, 0.92))
preview(rail, Matrix.Translation((1.5, 0.0, 0.92)))
bracket = handrail_bracket((0.1, 0.0, 0.92))
for x in (1.0, 1.9):
    preview(bracket, Matrix.Translation((x, 0.0, 0.92)))
sign_plate((2.8, 0.0, 2.24))
lifebelt((2.8, 0.0, 1.35))
print(triangles())
