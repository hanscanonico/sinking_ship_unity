"""The fittings of her baths, her squash court, her rooms of service and her wheelhouse, built in the live Blender: exec this file there (it reads kit.py beside it).

Assets/Game/ServiceFittings.cs says where each is set down, by the Godot game's LinerBath,
LinerSquash, LinerService and HelmDressing. A part on a wall has the wall's face as Y = 0
and stands out of it toward -Y; one hung from a deckhead has the deckhead as Z = 0 and hangs
toward -Z. Under RoomWalls.Headroom (1.85 m) nothing stands more than FLAT out of its wall.
Sizes: W across X, H up Z, D out of the wall. A part "drawn out" is scaled along that axis
to the length her data gives it.

  pool_side       a metre of the swimming bath's pool's side, white tile with a blue course
                  under its rim, its outer face toward -Y, from its pivot at the rim's top
                  down a metre; drawn out to the pool's side and its height
  pool_rim        a square metre of its rim, its top at the pivot, 0.035 deep; drawn out to
                  each strip of the rim
  pool_water      a square metre of its water at the pivot over a basin of blue tile a metre
                  deep; drawn out to the water inside the rim and the pool's depth
  pool_ladder     the brass handles of its steps, up out of the water and over the rim, its
                  pivot on the rim's top over its inner edge, the water toward -Y (0.45 apart,
                  0.2 over the rim)
  tile_course     a metre of a blue course of tile at 1.25 m and a blue skirting, flat
  moorish_dado    a metre of the Turkish bath's dado: a field of blue tile in a green
                  border, a metre high
  niche           an arched niche of the Turkish bath, its back in shadow under a pointed
                  head in a bronze frame (0.58 wide, 1.06 to 1.88 high, 0.05 out)
  frieze          a metre of its green frieze under the deckhead, a bronze line along it,
                  from its pivot up 0.32 (0.05 out); drawn out to the deckhead
  bath_lantern    a Moorish brass lantern round a lamp's globe: a canopy, four ribs, a
                  pierced band at the globe and a drop under it (0.4 across, 0.62 deep)
  court_line      a metre of a squash court's red line, 0.05 broad, its pivot at its top at
                  its start, running along +X (0.005 out); drawn out and leant to its run
  gallery_fascia  a metre of the gallery's mahogany front, its pivot at its top's middle,
                  0.35 deep, facing -Y
  pan_rack        a 1.5 m bay of a galley's rack over a head's height: a bar 0.28 out on
                  brackets, its pivot on the wall at the bar's height, a copper pan, a
                  stockpot and a ladle hung from it (0.33 under the bar)
  dresser         a pine plate rack: plates on edge on three shelves behind rails under a
                  cornice, its pivot on the floor (1.4 wide, 0.95 to 1.8 high, 0.11 out)
  wall_bars       a bay of a gymnasium's wall bars (0.6 wide, 2.28 high, 0.08 out)
  plaque          an engraved brass plaque on a teak board, its middle at the pivot (0.4 by
                  0.28, 0.022 out)
  pigeonholes     a bay of an office's pigeonholes, four by four, letters and parcels in
                  some (0.96 wide, 0.95 to 1.75 high, 0.11 out)
  mail_sack       a mail sack on its hook over a head's height, from its pivot up (0.27
                  across, 0.02 to 0.43 high, 0.27 out)
  wheel_stand     the wheelhouse's wheel on its telemotor between the binnacle and the
                  engine-order telegraph, flat on the forward wall (1.37 wide, 1.41 high,
                  0.11 out)
  chart_case      a chart in a frame over a shallow case of two drawers (1.0 wide, 0.46 to
                  1.75 high, 0.105 out)
  voice_pipe      a brass voice pipe from its bell mouth at the pivot up a metre (0.09
                  across); drawn out to the deckhead
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

FLAT = 0.11


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=1):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def side_profile(outline, x0, x1):
    """A profile of (y, z) points drawn out along X from x0 to x1: a moulding."""
    bm = bmesh.new()
    ends = [[bm.verts.new((x, y, z)) for y, z in outline] for x in (x0, x1)]
    bm.faces.new(ends[0])
    bm.faces.new(list(reversed(ends[1])))
    count = len(outline)
    for k in range(count):
        n = (k + 1) % count
        bm.faces.new((ends[0][k], ends[1][k], ends[1][n], ends[0][n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def knob(x, z, y0, out, radius=0.01):
    bm = lathe([(0.0, 0.0), (radius * 0.5, 0.0), (radius * 0.5, out * 0.5), (radius, out * 0.75), (radius * 0.85, out), (0.0, out)], 10, "-Y")
    return move(bm, (x, y0, z))


def pool_side(at):
    owner = part("pool_side", at)
    white = [slab(-0.5, 0.5, 0.0, 0.02, -1.0, -0.14), slab(-0.5, 0.5, 0.0, 0.02, -0.08, 0.0)]
    blue = [slab(-0.5, 0.5, -0.001, 0.02, -0.14, -0.08)]
    mesh(owner, "White", join(*white), 35.0)
    mesh(owner, "Faience", join(*blue), 35.0)
    return owner


def pool_rim(at):
    owner = part("pool_rim", at)
    mesh(owner, "White", slab(-0.5, 0.5, -0.5, 0.5, -0.035, 0.0), 35.0)
    return owner


def pool_water(at):
    owner = part("pool_water", at)
    water = slab(-0.5, 0.5, -0.5, 0.5, -0.006, 0.0)
    basin = slab(-0.5, 0.5, -0.5, 0.5, -1.0, -0.006)
    # Only its inside is seen: the walls and the floor facing in, its lid open under the water.
    top = [face for face in basin.faces if face.normal.z > 0.5]
    bmesh.ops.delete(basin, geom=top, context="FACES")
    lane = slab(-0.45, 0.45, -0.03, 0.03, -0.995, -0.99)
    mesh(owner, "Glass", water, 35.0)
    mesh(owner, "Faience", basin, 35.0, inward=True)
    mesh(owner, "Dark", lane, 35.0)
    return owner


def pool_ladder(at):
    owner = part("pool_ladder", at)
    brass = []
    for x in (-0.225, 0.225):
        points = [(x, -0.06, -0.7), (x, -0.06, 0.05)]
        points += [Vector((x, -0.06 + 0.11 * (1 - math.cos(a)), 0.05 + 0.15 * math.sin(a))) for a in [math.radians(d) for d in range(15, 181, 15)]]
        points[-1] = Vector((x, 0.16, 0.05))
        points.append(Vector((x, 0.16, 0.0)))
        brass.append(tube(points, 0.0175, 10))
        brass.append(move(cylinder(0.035, 0.008, 16, "Z"), (x, 0.16, 0.0)))
    for z in (-0.25, -0.5):
        brass.append(slab(-0.225, 0.225, -0.11, -0.04, z - 0.02, z, 0.004, 1))
    mesh(owner, "Brass", join(*brass), 40.0)
    return owner


def tile_course(at):
    owner = part("tile_course", at)
    blue = [slab(-0.5, 0.5, -0.006, 0.0, 0.0, 0.15), slab(-0.5, 0.5, -0.006, 0.0, 1.21, 1.29)]
    mesh(owner, "Faience", join(*blue), 35.0)
    return owner


def moorish_dado(at):
    owner = part("moorish_dado", at)
    green = [slab(-0.5, 0.5, -0.006, 0.0, 0.0, 0.06), slab(-0.5, 0.5, -0.006, 0.0, 0.94, 1.0),
             slab(-0.5, -0.44, -0.006, 0.0, 0.06, 0.94), slab(0.44, 0.5, -0.006, 0.0, 0.06, 0.94)]
    green.append(slab(-0.5, 0.5, -0.016, 0.0, 0.97, 1.0, 0.004, 1))
    blue = [slab(-0.44, 0.44, -0.009, 0.0, 0.06, 0.94)]
    # A star of green let into each field's middle.
    star = []
    for k in range(8):
        angle = math.pi / 8 + k * math.pi / 4
        star.append((0.12 * math.cos(angle) if k % 2 == 0 else 0.07 * math.cos(angle), 0.5 + (0.12 * math.sin(angle) if k % 2 == 0 else 0.07 * math.sin(angle))))
    green.append(move(prism(star, 0.004, "-Y"), (0.0, -0.011, 0.0)))
    mesh(owner, "Celadon", join(*green), 35.0)
    mesh(owner, "Faience", join(*blue), 35.0)
    return owner


def niche(at):
    owner = part("niche", at)
    half = 0.25
    frame = 0.04
    head = []
    for k in range(9):
        t = k / 8
        # A pointed arch: two arcs from the springing to the crown.
        angle = math.radians(180 - 60 * t)
        head.append((half + 0.5 * math.cos(angle) + 0.0, 1.65 + 0.43 * math.sin(angle)))
    outline = [(-half, 1.1), (half, 1.1), (half, 1.65)]
    right = [(half - (0.5 + 0.5 * math.cos(math.radians(180 - 60 * k / 8))) + 0.0, 1.65 + 0.22 * math.sin(math.radians(180 - 90 * k / 8))) for k in range(9)]
    arch = [(half - half * (1 - math.cos(math.radians(90 * k / 8))), 1.65 + 0.22 * math.sin(math.radians(90 * k / 8))) for k in range(9)]
    outline = [(-half, 1.1), (half, 1.1)] + arch[:-1] + [(0.0, 1.87)] + [(-x, z) for x, z in reversed(arch[:-1])]
    back = move(prism(outline, 0.004, "-Y"), (0.0, -0.008, 0.0))
    brass = [slab(-half - frame, half + frame, -0.05, 0.0, 1.06, 1.1, 0.004, 1)]
    for side in (-1, 1):
        brass.append(slab(side * half - (frame if side < 0 else 0.0), side * half + (frame if side > 0 else 0.0), -0.05, 0.0, 1.1, 1.65, 0.004, 1))
        brass.append(tube([(side * (x + frame * 0.5), -0.03, z) for x, z in arch] + [(0.0, -0.03, 1.89)], frame * 0.5, 6))
    mesh(owner, "Dark", back, 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    return owner


def frieze(at):
    owner = part("frieze", at)
    green = [slab(-0.5, 0.5, -0.05, 0.0, 0.0, 0.32)]
    for k in range(4):
        x = -0.375 + k * 0.25
        green.append(move(prism([(-0.08, 0.16), (0.0, 0.26), (0.08, 0.16), (0.0, 0.06)], 0.006, "-Y"), (x, -0.053, 0.0)))
    brass = [slab(-0.5, 0.5, -0.054, -0.05, 0.038, 0.062), slab(-0.5, 0.5, -0.055, 0.0, -0.006, 0.0)]
    mesh(owner, "Celadon", join(*green), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    return owner


def bath_lantern(at):
    owner = part("bath_lantern", at)
    brass = [lathe([(0.0, 0.0), (0.12, 0.0), (0.1, -0.03), (0.04, -0.05), (0.0, -0.05)], 16, "Z")]
    for k in range(4):
        angle = math.pi / 4 + k * math.pi / 2
        c, s = math.cos(angle), math.sin(angle)
        brass.append(tube([(0.05 * c, 0.05 * s, -0.04), (0.2 * c, 0.2 * s, -0.09), (0.2 * c, 0.2 * s, -0.27),
                           (0.08 * c, 0.08 * s, -0.42)], 0.007, 6))
    # The pierced band: a ring at top and bottom and a lattice of slender bars between.
    for z in (-0.09, -0.27):
        brass.append(tube(arc((0.0, 0.0, z), 0.2, 0, 360, 24, "XY")[:-1], 0.008, 6, closed=True))
    for k in range(16):
        angle = 2 * math.pi * k / 16
        a = 2 * math.pi * (k + 0.5) / 16
        brass.append(tube([(0.2 * math.cos(angle), 0.2 * math.sin(angle), -0.09), (0.2 * math.cos(a), 0.2 * math.sin(a), -0.18),
                           (0.2 * math.cos(angle), 0.2 * math.sin(angle), -0.27)], 0.003, 4))
    brass.append(lathe([(0.0, -0.3), (0.12, -0.3), (0.06, -0.42), (0.03, -0.5), (0.015, -0.56), (0.0, -0.62)], 16, "Z"))
    glass = [lathe([(0.0, -0.3), (0.11, -0.3), (0.05, -0.41), (0.0, -0.41)], 16, "Z")]
    mesh(owner, "Brass", join(*brass), 40.0)
    mesh(owner, "Opal", join(*glass), 40.0)
    return owner


def court_line(at):
    owner = part("court_line", at)
    mesh(owner, "Signal", slab(0.0, 1.0, -0.005, 0.0, -0.05, 0.0), 35.0)
    return owner


def gallery_fascia(at):
    owner = part("gallery_fascia", at)
    wood = [slab(-0.5, 0.5, -0.03, 0.0, -0.35, 0.0)]
    wood.append(slab(-0.5, 0.5, -0.045, 0.0, -0.35, -0.32, 0.004, 1))
    wood.append(slab(-0.5, 0.5, -0.045, 0.0, -0.03, 0.0, 0.004, 1))
    wood.append(slab(-0.44, 0.44, -0.04, -0.03, -0.29, -0.06, 0.006, 2))
    mesh(owner, "Wood", join(*wood), 35.0)
    return owner


def pan_rack(at):
    owner = part("pan_rack", at)
    iron = [slab(-0.75, 0.75, -0.295, -0.265, -0.03, 0.0, 0.003, 1)]
    for x in (-0.7, 0.7):
        iron.append(slab(x - 0.015, x + 0.015, -0.295, 0.0, 0.0, 0.03, 0.003, 1))
        iron.append(tube([(x, -0.005, -0.18), (x, -0.25, 0.0)], 0.008, 6))
    for x in (-0.5, 0.0, 0.5):
        iron.append(tube([(x, -0.28, -0.03), (x, -0.28, -0.07)], 0.004, 4))
    copper = []
    # A copper pan by its handle, a stockpot by its bail, a ladle by its hook.
    pan = lathe([(0.0, 0.0), (0.1, 0.0), (0.11, 0.06), (0.105, 0.06), (0.095, 0.006), (0.0, 0.006)], 20, "Z")
    bmesh.ops.rotate(pan, verts=pan.verts, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(math.pi / 2, 3, "X"))
    move(pan, (-0.5, -0.25, -0.2))
    copper.append(pan)
    copper.append(slab(-0.512, -0.488, -0.3, -0.25, -0.1, -0.07, 0.003, 1))
    pot = lathe([(0.0, -0.33), (0.085, -0.33), (0.09, -0.32), (0.09, -0.16), (0.084, -0.16), (0.084, -0.325), (0.0, -0.325)], 20, "Z")
    move(pot, (0.0, -0.28, 0.0))
    copper.append(pot)
    iron.append(tube(arc((0.0, -0.28, -0.16), 0.09, 0, 180, 10, "XZ"), 0.003, 4))
    ladle = [tube([(0.5, -0.28, -0.07), (0.5, -0.28, -0.25)], 0.006, 6)]
    bowl = lathe([(0.0, 0.0), (0.04, 0.01), (0.05, 0.04), (0.046, 0.04), (0.0, 0.006)], 14, "Z")
    move(bowl, (0.5, -0.28, -0.3))
    ladle.append(bowl)
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Brass", join(*copper, *ladle), 40.0)
    return owner


def dresser(at):
    owner = part("dresser", at)
    wood = [slab(-0.7, 0.7, -0.015, 0.0, 0.95, 1.8)]
    for x in (-0.7, 0.7):
        wood.append(slab(x - 0.02 if x > 0 else x, x if x > 0 else x + 0.02, -0.11, 0.0, 0.95, 1.8, 0.003, 1))
    shelves = [0.95, 1.22, 1.49]
    for z in shelves:
        wood.append(slab(-0.68, 0.68, -0.11, 0.0, z, z + 0.02, 0.003, 1))
        wood.append(slab(-0.68, 0.68, -0.105, -0.095, z + 0.07, z + 0.09))
    wood.append(side_profile([(0.0, 1.76), (-0.11, 1.76), (-0.11, 1.78), (-0.12, 1.79), (-0.12, 1.8), (0.0, 1.8)], -0.72, 0.72))
    white = []
    for z in shelves:
        for k in range(9):
            x = -0.6 + k * 0.15
            plate = lathe([(0.0, 0.0), (0.11, 0.0), (0.12, 0.012), (0.11, 0.014), (0.0, 0.006)], 18, "Z")
            bmesh.ops.rotate(plate, verts=plate.verts, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(math.radians(-80), 3, "X"))
            move(plate, (x, -0.03, z + 0.14))
            white.append(plate)
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "White", join(*white), 40.0)
    return owner


def wall_bars(at):
    owner = part("wall_bars", at)
    wood = [slab(-0.3, -0.26, -0.08, -0.01, 0.0, 2.28, 0.005, 1), slab(0.26, 0.3, -0.08, -0.01, 0.0, 2.28, 0.005, 1)]
    for k in range(15):
        z = 0.15 + k * 0.145
        wood.append(tube([(-0.26, -0.045, z), (0.26, -0.045, z)], 0.016, 8))
    iron = [slab(x - 0.025, x + 0.025, -0.012, 0.0, z - 0.04, z + 0.04) for x in (-0.28, 0.28) for z in (0.3, 2.1)]
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "Iron", join(*iron), 35.0)
    return owner


def plaque(at):
    owner = part("plaque", at)
    wood = slab(-0.2, 0.2, -0.016, 0.0, -0.14, 0.14, 0.006, 2)
    brass = [slab(-0.17, 0.17, -0.02, -0.016, -0.11, 0.11, 0.002, 1)]
    dark = [slab(-0.13, 0.13, -0.0205, -0.02, z - 0.006, z + 0.006) for z in (0.06, 0.02, -0.02, -0.06)]
    brass += [move(cylinder(0.008, 0.004, 8, "-Y", 0.0, 0.02), (x, 0.0, z)) for x in (-0.15, 0.15) for z in (-0.09, 0.09)]
    mesh(owner, "Wood", wood, 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "Dark", join(*dark), 35.0)
    return owner


def pigeonholes(at):
    owner = part("pigeonholes", at)
    wood = [slab(-0.48, 0.48, -0.01, 0.0, 0.95, 1.75)]
    for k in range(5):
        x = -0.48 + k * 0.24
        wood.append(slab(x - 0.01, x + 0.01, -0.1, 0.0, 0.94, 1.76, 0.002, 1))
    for k in range(5):
        z = 0.95 + k * 0.2
        wood.append(slab(-0.49, 0.49, -0.1, 0.0, z - 0.01, z + 0.01, 0.002, 1))
    linen = []
    canvas = []
    for column in range(4):
        for row in range(4):
            fill = (column * 7 + row * 3) % 5
            if fill > 2:
                continue
            x = -0.36 + column * 0.24
            low = 0.96 + row * 0.2
            tall = (0.04, 0.09, 0.13)[fill]
            piece = slab(x - 0.08, x + 0.08, -0.085, -0.02, low, low + tall, 0.004, 1)
            (linen if fill < 2 else canvas).append(piece)
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "Linen", join(*linen), 35.0)
    mesh(owner, "Canvas", join(*canvas), 35.0)
    return owner


def mail_sack(at):
    owner = part("mail_sack", at)
    iron = [tube([(0.0, -0.002, 0.43), (0.0, -0.12, 0.43), (0.0, -0.14, 0.45)], 0.008, 6), slab(-0.02, 0.02, -0.006, 0.0, 0.41, 0.46)]
    sack = lathe([(0.0, 0.02), (0.08, 0.025), (0.125, 0.07), (0.13, 0.2), (0.11, 0.3), (0.06, 0.36), (0.025, 0.4), (0.0, 0.41)], 14, "Z")
    bmesh.ops.scale(sack, vec=(1.0, 0.9, 1.0), verts=sack.verts)
    move(sack, (0.0, -0.135, 0.0))
    tie = move(cylinder(0.03, 0.03, 10, "Z", 0.004, 0.37), (0.0, -0.135, 0.0))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Canvas", join(sack, tie), 50.0)
    return owner


def wheel_stand(at):
    owner = part("wheel_stand", at)
    wood = []
    brass = []
    iron = []
    # The telemotor's column under the wheel, a half round against the wall.
    column = lathe([(0.0, 0.0), (0.16, 0.0), (0.16, 0.06), (0.12, 0.1), (0.1, 0.8), (0.12, 0.85), (0.12, 0.95), (0.0, 0.95)], 24, "Z")
    bmesh.ops.scale(column, vec=(1.0, 0.45, 1.0), verts=column.verts)
    bmesh.ops.delete(column, geom=[v for v in column.verts if v.co.y > 0.001], context="VERTS")
    brass.append(column)
    brass.append(move(cylinder(0.05, 0.04, 16, "-Y", 0.004, 0.02), (0.0, 0.0, 1.0)))
    # The wheel: its rim, eight spokes with turned handles past it, standing in the wall's plane.
    hub = Vector((0.0, -0.075, 1.0))
    wood.append(tube(arc(hub, 0.36, 0, 360, 40, "XZ")[:-1], 0.022, 8, closed=True))
    for k in range(8):
        angle = 2 * math.pi * k / 8
        c, s = math.cos(angle), math.sin(angle)
        brass.append(tube([hub + Vector((0.05 * c, 0.0, 0.05 * s)), hub + Vector((0.36 * c, 0.0, 0.36 * s))], 0.012, 6))
        handle = lathe([(0.0, 0.0), (0.014, 0.0), (0.018, 0.04), (0.013, 0.08), (0.0, 0.1)], 10, "Z")
        bmesh.ops.rotate(handle, verts=handle.verts, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(-angle + math.pi / 2, 3, "Y"))
        move(handle, hub + Vector((0.38 * c, 0.0, 0.38 * s)))
        wood.append(handle)
    brass.append(move(cylinder(0.055, 0.03, 16, "-Y", 0.004, 0.06), (0.0, 0.0, 1.0)))
    # The binnacle on its pedestal, half round, its brass hood with a window.
    for x, kind in ((-0.52, "binnacle"), (0.52, "telegraph")):
        pedestal = lathe([(0.0, 0.0), (0.13, 0.0), (0.13, 0.05), (0.09, 0.09), (0.07, 0.8), (0.1, 0.9), (0.0, 0.9)], 20, "Z")
        bmesh.ops.scale(pedestal, vec=(1.0, 0.7, 1.0), verts=pedestal.verts)
        bmesh.ops.delete(pedestal, geom=[v for v in pedestal.verts if v.co.y > 0.001], context="VERTS")
        move(pedestal, (x, 0.0, 0.0))
        (wood if kind == "binnacle" else iron).append(pedestal)
        if kind == "binnacle":
            hood = lathe([(0.15, 0.9), (0.15, 1.05), (0.13, 1.15), (0.08, 1.22), (0.0, 1.25)], 20, "Z")
            bmesh.ops.scale(hood, vec=(1.0, 0.7, 1.0), verts=hood.verts)
            bmesh.ops.delete(hood, geom=[v for v in hood.verts if v.co.y > 0.001], context="VERTS")
            move(hood, (x, 0.0, 0.0))
            brass.append(hood)
            for side in (-1, 1):
                brass.append(move(lathe([(0.0, 0.0), (0.05, 0.0), (0.05, 0.002), (0.0, 0.002)], 16, "Z"), (x + side * 0.2, -0.05, 1.0)))
                iron.append(move(cylinder(0.05, 0.1, 16, "-Y", 0.004, 0.0), (x + side * 0.2, 0.0, 1.0)))
        else:
            # The telegraph's dial, its handles at full ahead.
            brass.append(move(cylinder(0.17, 0.06, 32, "-Y", 0.01, 0.0), (x, 0.0, 1.18)))
            iron.append(move(cylinder(0.15, 0.002, 32, "-Y", 0.0, 0.06), (x, 0.0, 1.18)))
            dial = move(cylinder(0.14, 0.002, 32, "-Y", 0.0, 0.062), (x, 0.0, 1.18))
            brass.append(tube([(x, -0.08, 1.18), (x + 0.1, -0.09, 1.32)], 0.01, 6))
            brass.append(move(lathe([(0.0, 0.0), (0.016, 0.0), (0.016, 0.05), (0.0, 0.06)], 10, "Z"), (x + 0.1, -0.09, 1.32)))
            mesh_dial = dial
    mesh(owner, "Wood", join(*wood), 40.0)
    mesh(owner, "Brass", join(*brass), 40.0)
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "White", mesh_dial, 35.0)
    return owner


def chart_case(at):
    owner = part("chart_case", at)
    wood = [slab(-0.5, 0.5, -0.105, 0.0, 0.46, 0.94, 0.004, 1)]
    for z0, z1 in ((0.5, 0.7), (0.72, 0.92)):
        wood.append(slab(-0.47, 0.47, -0.11, -0.1, z0, z1, 0.004, 1))
    wood.append(slab(-0.52, 0.52, -0.105, 0.0, 0.94, 0.97, 0.004, 1))
    brass = [slab(-0.07, 0.07, -0.118, -0.11, z, z + 0.02, 0.002, 1) for z in (0.59, 0.81)]
    frame = [slab(-0.42, 0.42, -0.02, 0.0, 1.1, 1.13), slab(-0.42, 0.42, -0.02, 0.0, 1.72, 1.75),
             slab(-0.42, -0.39, -0.02, 0.0, 1.13, 1.72), slab(0.39, 0.42, -0.02, 0.0, 1.13, 1.72)]
    chart = slab(-0.39, 0.39, -0.008, 0.0, 1.13, 1.72)
    ink = [slab(-0.3 + k * 0.08, -0.29 + k * 0.08, -0.0085, -0.008, 1.2, 1.65) for k in range(8)]
    ink += [slab(-0.35, 0.35, -0.0085, -0.008, z, z + 0.004) for z in (1.3, 1.45, 1.6)]
    mesh(owner, "Wood", join(*wood, *frame), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "Linen", chart, 35.0)
    mesh(owner, "Serge", join(*ink), 35.0)
    return owner


def voice_pipe(at):
    owner = part("voice_pipe", at)
    brass = [tube([(0.0, -0.04, 0.05), (0.0, -0.04, 1.0)], 0.025, 12)]
    brass.append(lathe([(0.025, 0.06), (0.045, 0.0), (0.04, -0.005), (0.022, 0.05)], 16, "Z"))
    move(brass[-1], (0.0, -0.04, 0.0))
    brass.append(move(lathe([(0.0, 0.0), (0.045, 0.0), (0.045, 0.006), (0.0, 0.008)], 16, "-Z"), (0.0, -0.04, -0.005)))
    for z in (0.3, 0.8):
        brass.append(slab(-0.02, 0.02, -0.04, 0.0, z - 0.012, z + 0.012, 0.002, 1))
    mesh(owner, "Brass", join(*brass), 40.0)
    return owner


clear()
stage()
backdrop = slab(-1.0, 13.0, 0.0, 0.05, 0.0, 2.6)
holder = part("preview wall", (0.0, 0.0, 0.0))
data = bpy.data.meshes.new("preview wall")
backdrop.to_mesh(data)
backdrop.free()
shown = bpy.data.objects.new("preview wall.White", data)
shown.data.materials.append(finish("White"))
bpy.context.scene.collection.objects.link(shown)
shown.parent = holder
side = pool_side((0.5, -1.0, 1.0))
rim = pool_rim((0.5, -1.15, 1.0))
water = pool_water((0.5, -2.0, 1.0))
pool_ladder((0.5, -1.3, 1.0))
tile_course((-0.4, 0.0, 0.0))
moorish_dado((1.4, 0.0, 0.0))
niche((1.4, 0.0, 0.0))
frieze((1.4, 0.0, 1.95))
bath_lantern((2.6, -1.0, 2.6))
line = court_line((2.2, 0.0, 2.0))
gallery_fascia((3.5, 0.0, 2.6))
pan_rack((3.5, 0.0, 2.25))
dresser((3.5, 0.0, 0.0))
wall_bars((5.0, 0.0, 0.0))
plaque((5.8, 0.0, 1.5))
pigeonholes((7.0, 0.0, 0.0))
mail_sack((8.2, 0.0, 1.85))
wheel_stand((9.6, 0.0, 0.0))
chart_case((11.2, 0.0, 0.0))
voice_pipe((12.3, 0.0, 1.3))
print(triangles())
