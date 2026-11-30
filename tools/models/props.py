"""Her loose props, built in the live Blender: exec this file there (it reads kit.py beside it).

Each part is one prop of her data, drawn where the match has it (Assets/Game/PropModels.cs):
its pivot is the middle of the prop's underside, its front toward -Y (the way the prop
faces, ShipProp.FacingDeg), and it is made to the size of its kind's box — RADIUS ×
ShipDrawing.CrateSide either side of the pivot, HEIGHT tall — and drawn scaled to the box of
the prop it stands for. Sizes: W across X, D along Y, H up Z.

  cargo_crate   a crate of cargo: planked sides and lid on corner posts, battens round its
                foot and its lid, a brace across each side, a rope lashing over it and a
                stencilled mark (0.765 by 0.765, 0.8)
  dining_table  a saloon's table for four under a white cloth hanging over its edges, on a
                turned pedestal with four claw feet (0.935 by 0.935, 0.75)
  dining_chair  a saloon's oak dining chair: turned front legs, its seat and its back
                upholstered in leather under a carved top rail (0.425 by 0.425, 0.9)
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

CRATE = (0.765, 0.8)
TABLE = (0.935, 0.75)
CHAIR = (0.425, 0.9)


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=1):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def cargo_crate(at):
    owner = part("cargo_crate", at)
    half = CRATE[0] / 2
    high = CRATE[1]
    tread = [slab(-half + 0.02, half - 0.02, -half + 0.02, half - 0.02, 0.0, high - 0.02)]
    # Planks on each side, a hair proud of the body with gaps between, battens round foot and lid.
    planks = 5
    for side in range(4):
        turn_ = Matrix.Rotation(math.pi / 2 * side, 4, "Z")
        pieces = []
        for k in range(planks):
            z0 = 0.06 + k * (high - 0.12) / planks + 0.004
            z1 = 0.06 + (k + 1) * (high - 0.12) / planks - 0.004
            pieces.append(slab(-half + 0.04, half - 0.04, -half, -half + 0.02, z0, z1, 0.004, 1))
        pieces.append(slab(-half + 0.04, half - 0.04, -half - 0.012, -half + 0.02, 0.0, 0.06, 0.004, 1))
        pieces.append(slab(-half + 0.04, half - 0.04, -half - 0.012, -half + 0.02, high - 0.06, high, 0.004, 1))
        # A brace from corner to corner.
        brace = slab(-0.035, 0.035, -half - 0.01, -half + 0.01, -0.42, 0.42, 0.004, 1)
        bmesh.ops.rotate(brace, verts=brace.verts, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(math.atan2(high - 0.12, CRATE[0] - 0.08), 3, "Y"))
        move(brace, (0.0, 0.0, high / 2))
        pieces.append(brace)
        whole = join(*pieces)
        bmesh.ops.transform(whole, matrix=turn_, verts=whole.verts)
        tread.append(whole)
    for x in (-1, 1):
        for y in (-1, 1):
            tread.append(slab(x * half - 0.045 if x > 0 else x * half - 0.0, x * half if x > 0 else x * half + 0.045,
                              y * half - 0.045 if y > 0 else y * half, y * half if y > 0 else y * half + 0.045, 0.0, high, 0.004, 1))
    for k in range(5):
        x0 = -half + 0.02 + k * (CRATE[0] - 0.04) / 5 + 0.003
        x1 = -half + 0.02 + (k + 1) * (CRATE[0] - 0.04) / 5 - 0.003
        tread.append(slab(x0, x1, -half + 0.02, half - 0.02, high - 0.02, high, 0.003, 1))
    rope = []
    for y in (-0.18, 0.18):
        rope.append(tube([(-half - 0.016, y, 0.03), (-half - 0.016, y, high + 0.012), (half + 0.016, y, high + 0.012),
                          (half + 0.016, y, 0.03)], 0.01, 6))
    stencil = [slab(-0.16, 0.16, -half - 0.0125, -half - 0.011, high / 2 - 0.09, high / 2 + 0.09)]
    mesh(owner, "Tread", join(*tread), 35.0)
    mesh(owner, "Canvas", join(*rope), 50.0)
    mesh(owner, "Iron", join(*stencil), 35.0)
    return owner


def dining_table(at):
    owner = part("dining_table", at)
    half = TABLE[0] / 2
    top = TABLE[1]
    hem = 0.42
    linen = []
    # The cloth: flat over the top, falling over each edge in soft folds, its corners rounded.
    bm = bmesh.new()
    rows = []
    steps = 40
    for z, out in ((top + 0.004, 0.0), (top - 0.01, 0.012), (top - 0.12, 0.03), (hem, 0.05)):
        ring = []
        for k in range(steps):
            t = k / steps
            side = int(t * 4)
            s = t * 4 - side
            # A square's outline, corner to corner, with a fold now and then.
            corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
            a, b = corners[side], corners[(side + 1) % 4]
            fold = 0.012 * math.sin(s * math.pi * 6) * (1.0 if z < top - 0.05 else 0.0)
            x = (a[0] + (b[0] - a[0]) * s) * (half + out)
            y = (a[1] + (b[1] - a[1]) * s) * (half + out)
            normal = Vector((b[1] - a[1], -(b[0] - a[0]), 0.0)).normalized()
            ring.append(bm.verts.new((x + normal.x * fold, y + normal.y * fold, z)))
        rows.append(ring)
    centre = bm.verts.new((0.0, 0.0, top + 0.004))
    for k in range(steps):
        bm.faces.new((centre, rows[0][k], rows[0][(k + 1) % steps]))
    for upper, lower in zip(rows, rows[1:]):
        for k in range(steps):
            n = (k + 1) % steps
            bm.faces.new((upper[k], lower[k], lower[n], upper[n]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.004)
    linen.append(bm)
    wood = [slab(-half + 0.02, half - 0.02, -half + 0.02, half - 0.02, top - 0.035, top - 0.004)]
    wood.append(lathe([(0.0, 0.08), (0.06, 0.08), (0.05, 0.14), (0.04, 0.2), (0.055, 0.25), (0.035, 0.3), (0.035, hem - 0.02),
                       (0.05, hem), (0.0, hem)], 16, "Z"))
    for k in range(4):
        angle = math.pi / 4 + k * math.pi / 2
        c, s = math.cos(angle), math.sin(angle)
        wood.append(tube([(0.04 * c, 0.04 * s, 0.14), (0.2 * c, 0.2 * s, 0.07), (0.3 * c, 0.3 * s, 0.03)], 0.025, 8))
        wood.append(move(lathe([(0.0, 0.0), (0.035, 0.0), (0.04, 0.025), (0.0, 0.05)], 10, "Z"), (0.3 * c, 0.3 * s, 0.0)))
    mesh(owner, "Linen", join(*linen), 50.0)
    mesh(owner, "Wood", join(*wood), 40.0)
    return owner


def dining_chair(at):
    owner = part("dining_chair", at)
    half = CHAIR[0] / 2
    seat = 0.46
    wood = []
    # Turned front legs, square back legs rising into the back's posts.
    for x in (-half + 0.03, half - 0.03):
        wood.append(move(lathe([(0.0, 0.0), (0.016, 0.0), (0.018, 0.05), (0.014, 0.1), (0.022, 0.17), (0.016, 0.24), (0.02, 0.3),
                                (0.022, seat - 0.06), (0.0, seat - 0.06)], 12, "Z"), (x, -half + 0.03, 0.0)))
        post = tube([(x, half - 0.03, 0.0), (x, half - 0.02, seat - 0.05), (x, half - 0.005, CHAIR[1] - 0.04)], 0.017, 6)
        wood.append(post)
        wood.append(move(lathe([(0.0, 0.0), (0.02, 0.0), (0.016, 0.02), (0.008, 0.04), (0.0, 0.045)], 10, "Z"), (x, half - 0.005, CHAIR[1] - 0.05)))
    # The seat's rails, stretchers low between the legs.
    wood.append(slab(-half + 0.015, half - 0.015, -half + 0.015, half - 0.015, seat - 0.1, seat - 0.04, 0.004, 1))
    for y in (-half + 0.03, half - 0.03):
        wood.append(slab(-half + 0.04, half - 0.04, y - 0.01, y + 0.01, 0.12, 0.15))
    wood.append(slab(-0.01, 0.01, -half + 0.04, half - 0.04, 0.12, 0.15))
    # The back: a carved top rail and a lower rail framing the leather panel.
    wood.append(slab(-half + 0.02, half - 0.02, half - 0.02, half + 0.012, CHAIR[1] - 0.09, CHAIR[1] - 0.03, 0.006, 2))
    wood.append(prism([(-0.08, 0.0), (0.08, 0.0), (0.05, 0.03), (0.0, 0.045), (-0.05, 0.03)], 0.03, "-Y", 0.004, 1))
    move(wood[-1], (0.0, half - 0.004, CHAIR[1] - 0.035))
    wood.append(slab(-half + 0.02, half - 0.02, half - 0.025, half - 0.0, seat + 0.07, seat + 0.1, 0.004, 1))
    leather = [slab(-half + 0.01, half - 0.01, -half + 0.01, half - 0.02, seat - 0.04, seat, 0.02, 3)]
    panel = slab(-half + 0.04, half - 0.04, half - 0.03, half - 0.005, seat + 0.1, CHAIR[1] - 0.09, 0.012, 2)
    bmesh.ops.rotate(panel, verts=panel.verts, cent=(0.0, half, seat + 0.1), matrix=Matrix.Rotation(math.radians(-4), 3, "X"))
    leather.append(panel)
    brass = []
    for x in [(-half + 0.012) + k * (CHAIR[0] - 0.024) / 9 for k in range(10)]:
        brass.append(move(lathe([(0.0, 0.0), (0.005, 0.0), (0.004, 0.003), (0.0, 0.004)], 6, "-Y"), (x, -half + 0.008, seat - 0.025)))
    mesh(owner, "Wood", join(*wood), 40.0)
    mesh(owner, "Leather", join(*leather), 40.0)
    mesh(owner, "Brass", join(*brass), 40.0)
    return owner


clear()
stage()
cargo_crate((0.0, 0.0, 0.0))
dining_table((1.4, 0.0, 0.0))
chair = dining_chair((2.6, 0.0, 0.0))
preview(chair, Matrix.Translation((1.4, -0.7, 0.0)) @ Matrix.Rotation(math.pi, 4, "Z"))
preview(chair, Matrix.Translation((1.4, 0.7, 0.0)))
print(triangles())
