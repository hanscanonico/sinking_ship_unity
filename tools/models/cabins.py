"""The fittings of her cabins' walls, built in the live Blender: exec this file there (it reads kit.py beside it).

Each part stands flat on a wall of a room people sleep in — a stateroom, a cabin, a block of
berths — or hangs over a head's height there (Assets/Game/CabinFittings.cs says where, by
the Godot game's CabinDressing and LinerBerths). A part on a wall has the wall's face as
Y = 0 and stands out of it toward -Y, its pivot on the floor under its middle unless said;
under RoomWalls.Headroom (1.85 m) nothing stands more than FLAT out of the wall, so a body
is never held off a wall by what hangs on it. Sizes: W across X, H up Z, D out of the wall.

  washstand      a White Star tip-up lavatory: a mahogany cabinet, its marble top and its
                 basin folded up behind a panelled front, a mirror over it in a moulded
                 frame and a towel on a brass rail at +X (0.8 wide from -0.3 to 0.5, 0.25 to
                 1.78 high, 0.1 out)
  locker         a tall wardrobe of two panelled doors, louvred at the top, brass knobs
                 (0.62 wide, 1.9 high, 0.12 out)
  curtains       curtains drawn back either side of a porthole under a brass rod, its pivot
                 at the glass's middle: made for a port GLASS across (0.76 wide, 0.05 out)
  coat           a greatcoat on a brass hook, its sleeves at its sides and a row of buttons
                 down its front (0.5 wide, 0.98 to 1.78 high, 0.1 out)
  luggage_rack   a shelf on brass brackets over a head's height, a strapped suitcase and a
                 rolled blanket on it (1.1 wide, 1.88 to 2.26 high, 0.28 out)
  picture        a framed seascape, a steamer on its horizon, its pivot at its middle
                 (0.3 wide, 0.23 high, 0.02 out)
  folded_berth   a berth folded up flat against its wall: its varnished underside in two
                 panels on brass hinges, its bedding showing over its top, two straps, a
                 chain at each end to the wall (1.9 wide, 0.41 to 1.66 high, 0.1 out)
  berth_chain    a chain a hung berth hangs by, from its pivot up 1 m along Z; drawn out to
                 its deckhead
  berth_post     a post an upper berth stands on at its outer corners, square POST, from its
                 pivot up 1 m; drawn out to the berth over it
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

GLASS = 0.32
FLAT = 0.12
POST = 0.05


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=2):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def panelled(x0, x1, z0, z1, back, face, margin=0.06, raised=0.008):
    """A panelled front: a frame of stiles and rails from depth back out to face, and a raised panel in it."""
    pieces = [
        slab(x0, x0 + margin, face, back, z0, z1, 0.003, 1),
        slab(x1 - margin, x1, face, back, z0, z1, 0.003, 1),
        slab(x0 + margin, x1 - margin, face, back, z0, z0 + margin, 0.003, 1),
        slab(x0 + margin, x1 - margin, face, back, z1 - margin, z1, 0.003, 1),
        slab(x0 + margin, x1 - margin, face + raised, back, z0 + margin, z1 - margin, 0.008, 2),
    ]
    return pieces


def side_prism(outline, x, thick):
    """A flat outline of (y, z) points drawn out thick across X about x: a bracket's web."""
    bm = bmesh.new()
    sides = [[bm.verts.new((x + off, y, z)) for y, z in outline] for off in (-thick / 2, thick / 2)]
    bm.faces.new(sides[0])
    bm.faces.new(list(reversed(sides[1])))
    count = len(outline)
    for k in range(count):
        n = (k + 1) % count
        bm.faces.new((sides[0][k], sides[1][k], sides[1][n], sides[0][n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def knob(x, z, y0, out):
    bm = lathe([(0.0, 0.0), (0.006, 0.0), (0.006, out * 0.5), (0.014, out * 0.75), (0.012, out), (0.0, out)], 10, "-Y")
    return move(bm, (x, y0, z))


def washstand(at):
    owner = part("washstand", at)
    wood = [slab(-0.3, 0.3, -0.085, 0.0, 0.25, 1.06, 0.004, 1)]
    wood += panelled(-0.27, 0.27, 0.3, 1.0, -0.085, -0.1, 0.05)
    # The marble top and splashback the basin folds up behind.
    white = [slab(-0.31, 0.31, -0.1, 0.0, 1.06, 1.09, 0.004, 1), slab(-0.31, 0.31, -0.02, 0.0, 1.09, 1.2, 0.003, 1)]
    brass = [slab(-0.07, 0.07, -0.11, -0.1, 0.9, 0.92, 0.003, 1)]
    # The mirror in its moulded frame.
    wood += [
        slab(-0.25, 0.25, -0.03, 0.0, 1.24, 1.28, 0.006, 1),
        slab(-0.25, 0.25, -0.03, 0.0, 1.74, 1.78, 0.006, 1),
        slab(-0.25, -0.21, -0.03, 0.0, 1.28, 1.74, 0.006, 1),
        slab(0.21, 0.25, -0.03, 0.0, 1.28, 1.74, 0.006, 1),
        slab(-0.21, 0.21, -0.012, 0.0, 1.28, 1.74),
    ]
    mirror = slab(-0.21, 0.21, -0.016, -0.012, 1.28, 1.74)
    # The towel rail beside it, a towel over it.
    brass.append(tube([(0.33, -0.005, 0.98), (0.33, -0.07, 0.98), (0.48, -0.07, 0.98), (0.48, -0.005, 0.98)], 0.007, 8))
    towel = join(slab(0.35, 0.46, -0.085, -0.075, 0.66, 0.985, 0.004, 1), slab(0.35, 0.46, -0.065, -0.055, 0.8, 0.985, 0.004, 1))
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "White", join(*white), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "Mirror", mirror, 35.0)
    mesh(owner, "Linen", towel, 35.0)
    return owner


def locker(at):
    owner = part("locker", at)
    wood = [slab(-0.31, 0.31, -0.08, 0.0, 0.0, 1.9, 0.004, 1)]
    wood.append(slab(-0.31, 0.31, -0.1, 0.0, 0.0, 0.08, 0.003, 1))
    wood.append(slab(-0.32, 0.32, -0.1, 0.0, 1.86, 1.9, 0.006, 1))
    for x0, x1 in ((-0.29, -0.005), (0.005, 0.29)):
        wood += panelled(x0, x1, 0.1, 1.84, -0.08, -0.095, 0.045)[:4]
        wood.append(slab(x0 + 0.045, x1 - 0.045, -0.088, -0.08, 0.145, 1.35, 0.006, 1))
        # Louvres at the top of each door.
        for k in range(8):
            z = 1.42 + k * 0.045
            wood.append(slab(x0 + 0.045, x1 - 0.045, -0.092, -0.08, z, z + 0.022))
    brass = [knob(x, 1.0, -0.095, 0.025) for x in (-0.03, 0.03)]
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    return owner


def drape(x_in, x_out, top, bottom, folds, depth):
    """A gathered curtain from a rod at top down to bottom, its folds waving out of the wall between x_in and x_out."""
    bm = bmesh.new()
    count = folds * 4
    rows = []
    for z, squeeze in ((top, 1.0), ((top + bottom) * 0.5, 0.7), (bottom, 0.55)):
        row = []
        for k in range(count + 1):
            share = k / count
            x = x_in + (x_out - x_in) * (1.0 - (1.0 - share) * squeeze) if x_in < x_out else x_in - (x_in - x_out) * (1.0 - (1.0 - share) * squeeze)
            y = -0.012 - depth * 0.5 * (1.0 - math.cos(2 * math.pi * folds * share))
            row.append(bm.verts.new((x, y, z)))
        rows.append(row)
    for upper, lower in zip(rows, rows[1:]):
        for k in range(count):
            bm.faces.new((upper[k], lower[k], lower[k + 1], upper[k + 1]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.006)
    return bm


def curtains(at):
    owner = part("curtains", at)
    rod = 0.3
    brass = [tube([(-0.38, -0.04, rod), (0.38, -0.04, rod)], 0.009, 8)]
    for side in (-1, 1):
        brass.append(lathe([(0.0, 0.0), (0.016, 0.004), (0.014, 0.022), (0.0, 0.03)], 10, "X") if side > 0 else
                     lathe([(0.0, 0.0), (0.016, -0.004), (0.014, -0.022), (0.0, -0.03)], 10, "X"))
        move(brass[-1], (side * 0.38, -0.04, rod))
        brass.append(slab(side * 0.35 - 0.006, side * 0.35 + 0.006, -0.04, 0.0, rod - 0.008, rod + 0.008, 0.002, 1))
    cloth = [drape(side * 0.2, side * 0.37, rod - 0.01, -0.3, 3, 0.03) for side in (-1, 1)]
    # The tie-backs, a band round each.
    cloth += [slab(side * 0.37 if side < 0 else 0.27, side * 0.27 if side < 0 else 0.37, -0.048, -0.01, -0.09, -0.07, 0.004, 1) for side in (-1, 1)]
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "Upholstery", join(*cloth), 50.0)
    return owner


def coat(at):
    owner = part("coat", at)
    brass = [tube([(0.0, -0.002, 1.76), (0.0, -0.04, 1.76), (0.0, -0.055, 1.78)], 0.006, 8),
             slab(-0.015, 0.015, -0.006, 0.0, 1.74, 1.79, 0.002, 1)]
    # The body: narrow at its collar, its shoulders sloping, its skirt flaring to its hem.
    outline = [(-0.07, 1.75), (-0.19, 1.69), (-0.22, 1.6), (-0.2, 1.3), (-0.245, 0.98),
               (0.245, 0.98), (0.2, 1.3), (0.22, 1.6), (0.19, 1.69), (0.07, 1.75)]
    body = prism(outline, 0.06, "-Y", 0.012, 2)
    move(body, (0.0, -0.05, 0.0))
    serge = [body]
    for side in (-1, 1):
        serge.append(tube([(side * 0.215, -0.05, 1.6), (side * 0.235, -0.05, 1.35), (side * 0.23, -0.055, 1.1)], 0.045, 8))
    collar = prism([(-0.075, 1.76), (-0.13, 1.66), (0.0, 1.62), (0.13, 1.66), (0.075, 1.76)], 0.02, "-Y", 0.004, 1)
    move(collar, (0.0, -0.085, 0.0))
    serge.append(collar)
    buttons = [move(cylinder(0.011, 0.006, 10, "-Y", 0.002), (0.03, -0.08, 1.52 - k * 0.12)) for k in range(4)]
    mesh(owner, "Brass", join(*brass, *buttons), 35.0)
    mesh(owner, "Serge", join(*serge), 40.0)
    return owner


def luggage_rack(at):
    owner = part("luggage_rack", at)
    wood = [slab(-0.55, 0.55, -0.28, 0.0, 1.98, 2.01, 0.004, 1)]
    for x in (-0.5, -0.17, 0.17, 0.5):
        wood.append(slab(x - 0.018, x + 0.018, -0.27, -0.01, 1.977, 1.98))
    brass = []
    for x in (-0.42, 0.42):
        brass.append(side_prism([(0.0, 1.88), (0.0, 1.98), (-0.26, 1.98)], x, 0.012))
    brass.append(tube([(-0.54, -0.27, 2.06), (0.54, -0.27, 2.06)], 0.007, 8))
    for x in (-0.54, 0.0, 0.54):
        brass.append(tube([(x, -0.27, 2.01), (x, -0.27, 2.06)], 0.006, 6))
    case = slab(-0.48, 0.08, -0.25, -0.02, 2.01, 2.21, 0.015, 2)
    straps = [slab(x - 0.02, x + 0.02, -0.255, -0.015, 2.005, 2.215, 0.003, 1) for x in (-0.33, -0.07)]
    handle = tube([(-0.25, -0.13, 2.21), (-0.25, -0.13, 2.24), (-0.15, -0.13, 2.24), (-0.15, -0.13, 2.21)], 0.008, 6)
    roll = cylinder(0.085, 0.4, 16, "X", 0.02)
    move(roll, (0.12, -0.13, 2.095))
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "Leather", join(case, handle), 35.0)
    mesh(owner, "Canvas", join(roll, *straps), 35.0)
    return owner


def picture(at):
    owner = part("picture", at)
    frame = [slab(-0.15, 0.15, -0.02, 0.0, -0.115, -0.09, 0.004, 1), slab(-0.15, 0.15, -0.02, 0.0, 0.09, 0.115, 0.004, 1),
             slab(-0.15, -0.125, -0.02, 0.0, -0.09, 0.09, 0.004, 1), slab(0.125, 0.15, -0.02, 0.0, -0.09, 0.09, 0.004, 1)]
    sky = slab(-0.125, 0.125, -0.01, 0.0, -0.02, 0.09)
    sea = slab(-0.125, 0.125, -0.01, 0.0, -0.09, -0.02)
    hull = slab(-0.06, 0.02, -0.013, -0.01, -0.03, -0.015)
    funnel = slab(-0.025, -0.012, -0.013, -0.01, -0.015, 0.012)
    mesh(owner, "Wood", join(*frame), 35.0)
    mesh(owner, "Linen", sky, 35.0)
    mesh(owner, "Serge", sea, 35.0)
    mesh(owner, "Iron", hull, 35.0)
    mesh(owner, "Canvas", funnel, 35.0)
    return owner


def folded_berth(at):
    owner = part("folded_berth", at)
    wood = [slab(-0.95, 0.95, -0.03, 0.0, 0.41, 1.6, 0.005, 1)]
    wood += [slab(-0.95, 0.95, -0.075, -0.03, 0.41, 0.46, 0.004, 1), slab(-0.95, 0.95, -0.075, -0.03, 1.55, 1.6, 0.004, 1)]
    wood += [slab(x0, x1, -0.075, -0.03, 0.46, 1.55, 0.004, 1) for x0, x1 in ((-0.95, -0.9), (-0.025, 0.025), (0.9, 0.95))]
    for x0, x1 in ((-0.9, -0.025), (0.025, 0.9)):
        wood.append(slab(x0 + 0.03, x1 - 0.03, -0.045, -0.03, 0.49, 1.52, 0.008, 2))
    brass = [slab(x - 0.06, x + 0.06, -0.08, -0.07, 0.42, 0.46, 0.002, 1) for x in (-0.6, 0.6)]
    brass += [cylinder(0.01, 0.12, 8, "X") for _ in (0, 1)]
    move(brass[-2], (-0.66, -0.075, 0.44))
    move(brass[-1], (0.54, -0.075, 0.44))
    # The bedding over its top: a mattress's edge, a blanket folded over it, the pillow's end.
    linen = [slab(-0.9, 0.9, -0.07, -0.005, 1.6, 1.64, 0.015, 2), slab(0.5, 0.88, -0.065, -0.01, 1.63, 1.66, 0.02, 2)]
    blanket = slab(-0.89, 0.45, -0.078, -0.005, 1.6, 1.65, 0.012, 2)
    straps = [slab(x - 0.025, x + 0.025, -0.1, -0.075, 0.6, 1.66, 0.003, 1) for x in (-0.5, 0.5)]
    iron = [tube([(side * 0.93, -0.06, 1.58), (side * 0.93, -0.01, 1.7)], 0.006, 6) for side in (-1, 1)]
    iron += [slab(side * 0.93 - 0.015, side * 0.93 + 0.015, -0.005, 0.0, 1.68, 1.72) for side in (-1, 1)]
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "Linen", join(*linen), 35.0)
    mesh(owner, "Serge", blanket, 35.0)
    mesh(owner, "Canvas", join(*straps), 35.0)
    mesh(owner, "Iron", join(*iron), 35.0)
    return owner


def berth_chain(at):
    owner = part("berth_chain", at)
    links = []
    count = 10
    for k in range(count):
        z = (k + 0.5) / count
        ring = tube(arc((0.0, 0.0, z), 0.03, 0, 360, 6, "XZ" if k % 2 == 0 else "YZ")[:-1], 0.004, 4, closed=True)
        bmesh.ops.scale(ring, vec=(0.5 if k % 2 == 0 else 1.0, 1.0 if k % 2 == 0 else 0.5, 1.4), verts=ring.verts,
                        space=Matrix.Translation((0.0, 0.0, -z)))
        links.append(ring)
    mesh(owner, "Iron", join(*links), 60.0)
    return owner


def berth_post(at):
    owner = part("berth_post", at)
    post = slab(-POST / 2, POST / 2, -POST / 2, POST / 2, 0.0, 1.0, 0.006, 1)
    mesh(owner, "Wood", post, 35.0)
    return owner


clear()
stage()
wall = bmesh.new()
backdrop = slab(-1.0, 8.5, 0.0, 0.05, 0.0, 2.4)
holder = part("preview wall", (0.0, 0.0, 0.0))
data = bpy.data.meshes.new("preview wall")
backdrop.to_mesh(data)
backdrop.free()
shown = bpy.data.objects.new("preview wall.White", data)
shown.data.materials.append(finish("White"))
bpy.context.scene.collection.objects.link(shown)
shown.parent = holder
washstand((0.0, 0.0, 0.0))
locker((1.0, 0.0, 0.0))
curtains((1.9, 0.0, 1.4))
coat((2.6, 0.0, 0.0))
luggage_rack((3.6, 0.0, 0.0))
picture((3.6, 0.0, 1.45))
folded_berth((5.5, 0.0, 0.0))
berth_chain((7.0, -0.3, 0.0))
berth_post((7.5, -0.3, 0.0))
print(triangles())
