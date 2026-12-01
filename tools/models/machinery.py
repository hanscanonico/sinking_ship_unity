"""Her machinery, built in the live Blender: exec this file there (it reads kit.py beside it).

Each part dresses a machinery box of her data — a box thicker than a wall and taller than
furniture standing on a machinery room's floor (Assets/Game/Machinery.cs says which box is
what, by the Godot game's EngineRoom and LinerBoiler) — or stands flat on one of that
room's walls. The game sets a box's part down on the box's foot, scaled along each axis to
the box, so its sides stand where the box's do and its top is the box's (Assets/Game/
MachineryFittings.cs). A part is made to the size given beside it here (L along X, D along
Y, H up Z), its pivot on the floor under the middle of its footprint; a part on a wall has
the wall's face as Y = 0 and stands out of it toward -Y no deeper than given.

  engine_bay      a bay of an inverted triple-expansion engine, one cylinder's: its bedplate,
                  its crankcase with an inspection door on either face, four columns at its
                  corners with the piston rod, crosshead, guides and connecting rod bright
                  between them, the cylinder block, and on it the cylinder in its lagging
                  under painted sheet steel, banded in brass, under its bright cover, its valve chest at +Y (2.0 by 2.0, 3.0); an
                  engine is so many bays along its length
  engine_controls the driver's station on an engine's after face: a gauge board of three
                  gauges, the starting wheel and the reversing lever (1.0 wide, 1.0 high, 0.1 out)
  aux_machine     a pump or a dynamo on its bedplate: a motor drum along X and a pump barrel,
                  flanged, its pipe up (1.0 by 1.0, 1.5)
  condenser       a condenser or a feed heater: a drum along X on saddles, its end covers
                  bolted, branches up from it (4.0 by 1.2, 2.0)
  boiler_shell    a double-ended Scotch boiler lying along X on its saddles, its riveted
                  seams round it, its ends flat FRONT_DEPTH inside its box (6.0 by 4.8, 4.8)
  boiler_front    the front on a boiler's end: three furnaces, their doors' air slots and
                  their ashpits glowing with the fire, the smoke box doors over them, two
                  water gauge glasses and the pressure gauge (4.8 across, 4.8 high, FRONT_DEPTH
                  out); on a bulkhead it is a boiler set in it, drawn smaller
  boiler_uptake   the uptake over a boiler into the casing under the deck (6.0 by 4.8, 1.0)
  side_pipe       a bare pipe along X, its centre PIPE_OUT off a wall (1.0 long, radius 0.05)
  pipe_flange     a pipe's bolted flange across X (radius 0.12)
  pipe_bracket    a clip holding a side pipe off its wall (0.1 wide, PIPE_OUT + 0.06 out)
  gauge_board     a board of two gauges on a bulkhead (0.76 wide, 0.48 high, 0.05 out)
  fire_buckets    a shelf of three red fire buckets on a bulkhead (0.9 wide, 0.2 out)
  coal_face       coal heaped against a bunker's face, a lump proud of the next (1.0 by 1.0,
                  0.05 out at most)
  stoking_tools   a shovel and a fire rake hung flat on a bunker's face (0.6 wide, 2.0 high, 0.06 out)
  lp_turbine      a low-pressure turbine (5.6 along X, her length; 7.6 by Y; 6.6 high): its
                  casing a drum along X, ribbed, split at its axis by a bolted joint, its end
                  covers coned in to the bearings on their pedestals, the shaft out at +X;
                  under it the exhaust trunk out to both sides, to the condensers; on top the
                  two receiver pipes the engines' exhaust comes in by, flanged at its top
Main steam pipes, each made along X through its pivot (the pipe's axis), STEAM_RADIUS round
its lagging; the game sets each along a leg of a route and scales it across to its line's:
  steam_pipe      a lagged pipe, its lagging's canvas painted white, banded at its ends (1.0 long)
  steam_flange    two bolted flanges at X = 0 on a bare neck, where lengths of pipe meet
  steam_bend      the cast bend or tee a pipe turns at, round at its pivot
  steam_valve     a stop valve on the line: its globe body flanged at either end, the bonnet,
                  yoke and spindle up +Z under its handwheel (0.6 long, 0.5 high over the axis)
  steam_clip      a strap round the pipe, its lug on top, a hanger's foot
  hanger_rod      the hanger's rod from the clip's lug up to the deckhead (1.0 high, drawn to it)
A gallery's floor:
  floor_grating   a metre of steel grating laid on a flat: bearing bars on edge along X
                  GRATING_PITCH apart, cross rods, a binding bar round it; its top GRATING_PROUD
                  over the deck it lies on (Z = 0), its bars sunk into it under that
"""

import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

FRONT_DEPTH = 0.12
PIPE_OUT = 0.08
STEAM_RADIUS = 0.1
GRATING_PITCH = 0.04
GRATING_PROUD = 0.012


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=2):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def disc_y(radius, y0, y1, x, z, segments=24, bevel=0.0):
    """A disc facing -Y, from depth y0 out to y1 (y1 < y0), centred on (x, z)."""
    bm = cylinder(radius, y0 - y1, segments, "Z", bevel, 0.0)
    move(bm, matrix=Matrix.Translation((x, y0, z)) @ Matrix.Rotation(math.pi / 2, 4, "X"))
    return bm


def ring_y(inner, outer, y0, y1, x, z, segments=24):
    """A flat ring facing -Y from depth y0 out to y1, centred on (x, z)."""
    bm = bmesh.new()
    rows = []
    for depth in (y0, y1):
        for radius in (inner, outer):
            rows.append([bm.verts.new((x + radius * math.cos(2 * math.pi * k / segments), depth,
                                       z + radius * math.sin(2 * math.pi * k / segments))) for k in range(segments)])
    in0, out0, in1, out1 = rows
    for k in range(segments):
        n = (k + 1) % segments
        for a, b in ((in1, out1), (out0, in0), (out0, out1), (in1, in0)):
            bm.faces.new((a[k], a[n], b[n], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def bolts_y(radius, count, y, x, z, size=0.03):
    """Bolt heads in a ring on a face looking -Y."""
    made = []
    for k in range(count):
        angle = 2 * math.pi * k / count
        made.append(move(hexagon(size, 0.015, "-Y"), (x + radius * math.cos(angle), y, z + radius * math.sin(angle))))
    return made


def gauge(x, y, z, radius, brass, white, iron):
    """A round gauge on a face looking -Y: a brass rim, a white dial, a needle."""
    brass.append(ring_y(radius * 0.85, radius, y, y - 0.025, x, z, 20))
    white.append(disc_y(radius * 0.86, y, y - 0.012, x, z, 20))
    iron.append(slab(x - 0.006, x + 0.006, y - 0.016, y - 0.012, z - 0.005, z + radius * 0.7))


def bands(l, d, z0, z1, depth=0.03):
    """A bright band round the faces of a block from one height to another, no wider than depth: its top is not seen bright."""
    return [slab(-l / 2, l / 2, -d / 2, -d / 2 + depth, z0, z1, 0.004), slab(-l / 2, l / 2, d / 2 - depth, d / 2, z0, z1, 0.004),
            slab(-l / 2, -l / 2 + depth, -d / 2, d / 2, z0, z1, 0.004), slab(l / 2 - depth, l / 2, -d / 2, d / 2, z0, z1, 0.004)]


def engine_bay(at):
    owner = part("engine_bay", at)
    l, d, h = 2.0, 2.0, 3.0
    iron, bright, brass = [], [], []
    case_top, columns_top, block_top = 0.24 * h, 0.55 * h, 0.63 * h
    # The bedplate, the crankcase on it, a bright band round its top.
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, 0.0, 0.14, 0.01))
    iron.append(slab(-l / 2, l / 2, -d / 2 + 0.02, d / 2 - 0.02, 0.14, case_top - 0.03, 0.01))
    bright += bands(l, d, case_top - 0.03, case_top)
    # An inspection door on either face of the crankcase: a plate, a brass-rimmed lid, a handle.
    for y in (-1.0, 1.0):
        face = y * (d / 2 - 0.02)
        door_z = (0.14 + case_top) / 2
        iron.append(slab(-0.32, 0.32, min(face, face + y * 0.012), max(face, face + y * 0.012), door_z - 0.22, door_z + 0.22, 0.008))
        for ring in (ring_y(0.09, 0.13, 0.0, -0.012, 0.0, door_z, 16),):
            move(ring, matrix=Matrix.Translation((0.0, face + y * 0.012, 0.0)) @ (Matrix.Identity(4) if y < 0 else Matrix.Rotation(math.pi, 4, "Z")))
            brass.append(ring)
        brass.append(slab(-0.08, 0.08, min(face + y * 0.012, face + y * 0.018), max(face + y * 0.012, face + y * 0.018), door_z + 0.15, door_z + 0.175, 0.004))
    # The columns at its corners, a foot flared on each.
    for x in (-1.0, 1.0):
        for y in (-1.0, 1.0):
            cx, cy = x * (l / 2 - 0.12), y * (d / 2 - 0.12)
            iron.append(slab(cx - 0.08, cx + 0.08, cy - 0.08, cy + 0.08, case_top, columns_top, 0.012))
            iron.append(slab(cx - 0.11, cx + 0.11, cy - 0.11, cy + 0.11, case_top, case_top + 0.12, 0.01))
            iron.append(slab(cx - 0.11, cx + 0.11, cy - 0.11, cy + 0.11, columns_top - 0.1, columns_top, 0.01))
    # The guides behind the rod, the rod, the crosshead and the connecting rod down into the case.
    head = (case_top + columns_top) / 2 + 0.1
    for y in (-1.0, 1.0):
        bright.append(slab(-0.24, -0.16, y * 0.22 - 0.03, y * 0.22 + 0.03, case_top + 0.05, columns_top - 0.05, 0.006))
        bright.append(slab(0.16, 0.24, y * 0.22 - 0.03, y * 0.22 + 0.03, case_top + 0.05, columns_top - 0.05, 0.006))
    iron.append(slab(-0.5, 0.5, -0.3, 0.3, case_top, case_top + 0.08, 0.01))
    bright.append(cylinder(0.07, columns_top - head, 16, "Z", 0.0, head))
    bright.append(slab(-0.16, 0.16, -0.2, 0.2, head - 0.09, head + 0.09, 0.015))
    iron.append(tube([(0.0, 0.0, head - 0.05), (0.14, 0.0, case_top + 0.02)], 0.07, 10))
    # The cylinder block, a bright cornice round its top.
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, columns_top, block_top - 0.04, 0.01))
    bright += bands(l, d, block_top - 0.04, block_top)
    # The cylinder in its lagging under painted sheet steel (#231: never the saloon's mahogany),
    # a brass band round it, under its bright cover.
    radius = 0.43 * d
    cover = h - 0.07
    iron.append(cylinder(radius, cover - block_top, 32, "Z", 0.0, block_top))
    for z in (block_top + (cover - block_top) * 0.3, block_top + (cover - block_top) * 0.75):
        brass.append(cylinder(radius + 0.012, 0.03, 32, "Z", 0.0, z))
    bright.append(cylinder(radius + 0.03, 0.04, 32, "Z", 0.008, cover))
    bright.append(lathe([(radius + 0.0, cover + 0.04), (radius * 0.85, cover + 0.06), (radius * 0.3, h - 0.005), (0.0, h)], 32))
    for k in range(12):
        a = 2 * math.pi * k / 12
        bright.append(move(hexagon(0.04, 0.02, "Z"), ((radius + 0.005) * math.cos(a), (radius + 0.005) * math.sin(a), cover + 0.04)))
    # The valve chest at +Y, its cover bolted.
    iron.append(slab(-0.32, 0.32, radius - 0.1, d / 2 - 0.03, block_top, block_top + (h - block_top) * 0.7, 0.02))
    bright.append(slab(-0.34, 0.34, radius - 0.12, d / 2 - 0.01, block_top + (h - block_top) * 0.7 - 0.03, block_top + (h - block_top) * 0.7, 0.006))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    return owner


def engine_controls(at):
    owner = part("engine_controls", at)
    iron, brass, white, bright = [], [], [], []
    # The gauge board, three gauges across it.
    iron.append(slab(-0.5, 0.5, -0.03, 0.0, 0.5, 0.95, 0.008))
    for x in (-0.31, 0.0, 0.31):
        gauge(x, -0.03, 0.73, 0.11, brass, white, iron)
    # The starting wheel under it, spokes to a hub, on its spindle.
    wx, wz = -0.25, 0.25
    brass.append(move(lathe([(0.15, -0.015), (0.17, -0.015), (0.17, 0.015), (0.15, 0.015), (0.15, -0.015)], 24, "-Y"), (wx, -0.07, wz)))
    for k in range(5):
        a = 2 * math.pi * k / 5
        bright.append(tube([(wx, -0.07, wz), (wx + 0.15 * math.cos(a), -0.07, wz + 0.15 * math.sin(a))], 0.01, 6))
    bright.append(move(cylinder(0.025, 0.07, 10, "-Y"), (wx, 0.0, wz)))
    # The reversing lever, its quadrant and its grip.
    bright.append(tube([(0.32, -0.04, 0.0), (0.38, -0.05, 0.42)], 0.016, 8))
    iron.append(slab(0.24, 0.48, -0.02, 0.0, 0.08, 0.16, 0.004))
    brass.append(move(cylinder(0.025, 0.07, 10, "Z", 0.008), (0.38, -0.05, 0.42)))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "White", join(*white), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    return owner


def aux_machine(at):
    owner = part("aux_machine", at)
    l, d, h = 1.0, 1.0, 1.5
    iron, bright, brass, white = [], [], [], []
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, 0.0, 0.12, 0.01))
    # The motor drum along X on its feet, a fan cowl at its end.
    iron.append(slab(-0.45, -0.05, -0.28, 0.28, 0.12, 0.3, 0.01))
    iron.append(move(cylinder(0.3, 0.42, 28, "X", 0.015), (-0.48, 0.0, 0.5)))
    bright.append(move(cylinder(0.31, 0.03, 28, "X", 0.005), (-0.36, 0.0, 0.5)))
    bright.append(move(cylinder(0.31, 0.03, 28, "X", 0.005), (-0.16, 0.0, 0.5)))
    bright.append(move(cylinder(0.06, 0.12, 12, "X"), (-0.06, 0.0, 0.5)))
    # The pump barrel, flanged at its foot and its head, its pipe up to the top.
    iron.append(cylinder(0.19, 0.95, 24, "Z", 0.01, 0.12))
    move(iron[-1], (0.25, 0.0, 0.0))
    for z in (0.12, 1.02):
        bright.append(move(cylinder(0.24, 0.05, 24, "Z", 0.008, z), (0.25, 0.0, 0.0)))
    iron.append(move(cylinder(0.08, h - 1.07, 12, "Z", 0.0, 1.07), (0.25, 0.0, 0.0)))
    bright.append(move(cylinder(0.13, 0.04, 16, "Z", 0.006, h - 0.04), (0.25, 0.0, 0.0)))
    iron.append(move(cylinder(0.07, 0.3, 12, "-Y"), (0.25, -0.2, 0.45)))
    bright.append(move(cylinder(0.12, 0.04, 16, "-Y", 0.006), (0.25, -0.46, 0.45)))
    gauge(0.25, -0.225, 0.85, 0.06, brass, white, iron)
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "White", join(*white), 35.0)
    return owner


def condenser(at):
    owner = part("condenser", at)
    l, d, h = 4.0, 1.2, 2.0
    iron, bright = [], []
    r = 0.55
    for x in (-1.3, 1.3):
        iron.append(slab(x - 0.12, x + 0.12, -d / 2, d / 2, 0.0, h / 2 - 0.2, 0.01))
    iron.append(move(cylinder(r, l - 0.24, 40, "X", 0.02), (-l / 2 + 0.12, 0.0, h / 2)))
    for x in (-l / 2 + 0.12, l / 2 - 0.17):
        bright.append(move(cylinder(r + 0.04, 0.05, 40, "X", 0.008), (x, 0.0, h / 2)))
    for x in (-l / 2, l / 2):
        cap = lathe([(r, 0.0), (r * 0.75, 0.08), (0.0, 0.12)], 32, "X")
        if x < 0:
            move(cap, matrix=Matrix.Translation((x + 0.12, 0.0, h / 2)) @ Matrix.Rotation(math.pi, 4, "Z"))
        else:
            move(cap, (x - 0.12, 0.0, h / 2))
        iron.append(cap)
    for x in (-0.9, 0.9):
        iron.append(move(cylinder(0.1, h - 0.04 - (h / 2 + r - 0.1), 14, "Z", 0.0, h / 2 + r - 0.1), (x, 0.0, 0.0)))
        bright.append(move(cylinder(0.16, 0.04, 16, "Z", 0.006, h - 0.04), (x, 0.0, 0.0)))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    return owner


def boiler_shell(at):
    owner = part("boiler_shell", at)
    l, d, h = 6.0, 4.8, 4.8
    iron, bright = [], []
    r = d / 2 - 0.05
    end = l / 2 - FRONT_DEPTH
    # The saddles it lies on, a plate under them.
    for x in (-1.9, 0.0, 1.9):
        iron.append(slab(x - 0.25, x + 0.25, -d / 2, d / 2, 0.0, h / 2 - r * 0.55, 0.01))
    iron.append(slab(-end, end, -d / 2 + 0.3, d / 2 - 0.3, 0.0, 0.15, 0.01))
    # The shell, its seams riveted round it, its ends flat.
    iron.append(move(cylinder(r, 2 * end, 64, "X", 0.03), (-end, 0.0, h / 2)))
    for x in (-end + 0.08, -end / 2, 0.0, end / 2, end - 0.11):
        iron.append(move(cylinder(r + 0.018, 0.06, 64, "X", 0.008), (x, 0.0, h / 2)))
    mesh(owner, "Iron", join(*iron), 30.0)
    return owner


def boiler_front(at):
    owner = part("boiler_front", at)
    d, h = 4.8, 4.8
    iron, bright, brass, white, glass, fire = [], [], [], [], [], []
    r = d / 2 - 0.05
    cz = h / 2
    out = -FRONT_DEPTH
    # The end plate's seam round its edge.
    iron.append(ring_y(r - 0.1, r, 0.0, -0.02, 0.0, cz, 48))
    # Three furnaces: a ring round each mouth, its door shut, the fire through its air slots,
    # each slot sunk in its register's frame, so the fire is seen down a bore (#231).
    furnace_z = 1.5
    for x in (-1.25, 0.0, 1.25):
        iron.append(ring_y(0.45, 0.58, 0.0, -0.05, x, furnace_z, 20))
        iron.append(disc_y(0.46, -0.02, -0.06, x, furnace_z, 20))
        for k in range(5):
            sx = x - 0.24 + 0.12 * k
            fire.append(slab(sx - 0.03, sx + 0.03, -0.061, -0.058, furnace_z - 0.2, furnace_z - 0.02))
            for side in (-1.0, 1.0):
                iron.append(slab(sx + side * 0.03 - 0.012, sx + side * 0.03 + 0.012, -0.09, -0.06, furnace_z - 0.21, furnace_z - 0.01, 0.002))
        iron.append(slab(x - 0.3, x + 0.3, -0.09, -0.06, furnace_z - 0.02, furnace_z + 0.01, 0.003))
        iron.append(slab(x - 0.3, x + 0.3, -0.09, -0.06, furnace_z - 0.23, furnace_z - 0.2, 0.003))
        brass.append(slab(x - 0.16, x + 0.16, -0.09, -0.06, furnace_z + 0.18, furnace_z + 0.22, 0.008))
        bright.append(move(cylinder(0.035, 0.05, 10, "-Y"), (x + 0.36, -0.06, furnace_z)))
        # The ashpit under it, its door a grate the embers glow through.
        fire.append(slab(x - 0.3, x + 0.3, -0.01, -0.005, 0.72, 0.88))
        for k in range(7):
            bx = x - 0.27 + 0.09 * k
            iron.append(slab(bx - 0.016, bx + 0.016, -0.04, -0.01, 0.72, 0.88))
        iron.append(slab(x - 0.34, x + 0.34, -0.045, 0.0, 0.68, 0.72, 0.004))
        iron.append(slab(x - 0.34, x + 0.34, -0.045, 0.0, 0.88, 0.92, 0.004))
    # The smoke box doors over the furnaces, hinged and dogged.
    for x in (-0.85, 0.85):
        iron.append(slab(x - 0.7, x + 0.7, -0.05, 0.0, 2.3, 3.35, 0.02))
        for z in (2.5, 3.15):
            bright.append(slab(x - 0.72, x - 0.5, -0.07, -0.05, z - 0.04, z + 0.04, 0.006))
        bright.append(move(cylinder(0.04, 0.03, 10, "-Y"), (x + 0.55, -0.05, 2.85)))
    # Two water gauge glasses either side over the doors, the pressure gauge between.
    for x in (-1.25, 1.25):
        brass.append(slab(x - 0.06, x + 0.06, -0.08, 0.0, 3.45, 3.55, 0.008))
        brass.append(slab(x - 0.06, x + 0.06, -0.08, 0.0, 4.05, 4.15, 0.008))
        glass.append(move(cylinder(0.025, 0.5, 10, "Z", 0.0, 3.55), (x, -0.05, 0.0)))
        brass.append(move(cylinder(0.012, 0.6, 6, "Z", 0.0, 3.5), (x + 0.04, -0.05, 0.0)))
    gauge(0.0, -0.02, 4.05, 0.22, brass, white, iron)
    # Stays' nuts across its upper part.
    for x in (-1.6, -0.55, 0.55, 1.6):
        for z in (3.7, 4.25):
            if abs(x) < 0.6 and z > 4.0:
                continue
            iron.append(move(hexagon(0.08, 0.04, "-Y"), (x, 0.0, z)))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "White", join(*white), 35.0)
    mesh(owner, "Glass", join(*glass), 35.0)
    mesh(owner, "Fire", join(*fire), 35.0)
    return owner


def boiler_uptake(at):
    owner = part("boiler_uptake", at)
    l, d, h = 6.0, 4.8, 1.0
    iron, bright = [], []
    iron.append(slab(-l / 2 + 0.3, l / 2 - 0.3, -d / 2 + 0.8, d / 2 - 0.8, 0.0, h * 0.55, 0.02))
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, h * 0.55, h, 0.02))
    bright += bands(l, d, h * 0.55, h * 0.55 + 0.06)
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    return owner


def side_pipe(at):
    owner = part("side_pipe", at)
    mesh(owner, "Iron", move(cylinder(0.05, 1.0, 12, "X"), (-0.5, -PIPE_OUT, 0.0)), 35.0)
    return owner


def pipe_flange(at):
    owner = part("pipe_flange", at)
    parts = [move(cylinder(0.12, 0.04, 18, "X", 0.006), (-0.02, 0.0, 0.0))]
    for k in range(6):
        a = 2 * math.pi * k / 6 + 0.3
        parts.append(move(cylinder(0.014, 0.06, 6, "X"), (-0.03, 0.095 * math.cos(a), 0.095 * math.sin(a))))
    mesh(owner, "Bright", join(*parts), 35.0)
    return owner


def pipe_bracket(at):
    owner = part("pipe_bracket", at)
    parts = [slab(-0.05, 0.05, -0.008, 0.0, -0.07, 0.07, 0.003),
             slab(-0.02, 0.02, -PIPE_OUT, 0.0, -0.065, -0.05, 0.003),
             tube([(0.0, -PIPE_OUT + 0.06 * math.cos(math.radians(a)), 0.06 * math.sin(math.radians(a))) for a in range(-90, 271, 30)], 0.008, 6)]
    mesh(owner, "Iron", join(*parts), 35.0)
    return owner


def gauge_board(at):
    owner = part("gauge_board", at)
    iron, brass, white = [], [], []
    iron.append(slab(-0.38, 0.38, -0.025, 0.0, 1.21, 1.69, 0.006))
    for x in (-0.18, 0.18):
        gauge(x, -0.025, 1.45, 0.09, brass, white, iron)
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "White", join(*white), 35.0)
    return owner


def fire_buckets(at):
    owner = part("fire_buckets", at)
    iron, red = [], []
    iron.append(slab(-0.45, 0.45, -0.2, 0.0, 0.95, 0.98, 0.004))
    for x in (-0.45, 0.45):
        iron.append(tube([(x * 0.95, 0.0, 0.8), (x * 0.95, -0.18, 0.95)], 0.01, 6))
    for x in (-0.28, 0.0, 0.28):
        bucket = lathe([(0.0, 0.0), (0.075, 0.0), (0.09, 0.23), (0.083, 0.23), (0.07, 0.01), (0.0, 0.01)], 18)
        move(bucket, (x, -0.1, 0.98))
        red.append(bucket)
        iron.append(tube([(x - 0.088, -0.1, 1.2), (x, -0.1, 1.3), (x + 0.088, -0.1, 1.2)], 0.004, 5))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Signal", join(*red), 35.0)
    return owner


def coal_face(at):
    owner = part("coal_face", at)
    rnd = random.Random(7)
    bm = bmesh.new()
    grid = 10
    verts = {}
    for i in range(grid + 1):
        for j in range(grid + 1):
            x, z = -0.5 + i / grid, j / grid
            edge = i in (0, grid) or j in (0, grid)
            proud = 0.012 if edge else 0.012 + rnd.random() * 0.036
            jitter = 0.0 if edge else (rnd.random() - 0.5) * 0.05
            verts[i, j] = bm.verts.new((x + jitter, -proud, z + (0.0 if edge else (rnd.random() - 0.5) * 0.05)))
    for i in range(grid):
        for j in range(grid):
            bm.faces.new((verts[i, j], verts[i + 1, j], verts[i + 1, j + 1], verts[i, j + 1]))
    # Lumps on it, each a few faces proud of the heap.
    lumps = []
    for k in range(14):
        x, z = -0.42 + rnd.random() * 0.84, 0.08 + rnd.random() * 0.84
        size = 0.04 + rnd.random() * 0.05
        lump = box((size * 1.3, 0.03, size), (x, -0.035, z), 0.0)
        bmesh.ops.rotate(lump, cent=(x, -0.035, z), matrix=Matrix.Rotation(rnd.random() * 3.0, 3, "Y"), verts=lump.verts)
        lumps.append(lump)
    mesh(owner, "Coal", join(bm, *lumps), 20.0)
    return owner


def stoking_tools(at):
    owner = part("stoking_tools", at)
    bright, wood, iron = [], [], []
    # The shovel, its blade down.
    bright.append(slab(-0.31, -0.05, -0.02, -0.012, 0.25, 0.57, 0.01))
    wood.append(tube([(-0.18, -0.03, 0.57), (-0.18, -0.03, 1.67)], 0.018, 8))
    wood.append(tube([(-0.26, -0.03, 1.67), (-0.1, -0.03, 1.67)], 0.016, 8))
    # The rake, its head up.
    iron.append(tube([(0.2, -0.025, 0.15), (0.2, -0.025, 1.95)], 0.015, 8))
    iron.append(slab(0.03, 0.37, -0.055, -0.005, 1.92, 1.97, 0.004))
    mesh(owner, "Bright", join(*bright), 35.0)
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "Iron", join(*iron), 35.0)
    return owner


def lp_turbine(at):
    owner = part("lp_turbine", at)
    l, d, h = 5.6, 7.6, 6.6
    iron, bright, brass, white = [], [], [], []
    axis_z, r = 3.55, 2.15
    drum = 1.95
    # The seating under it all, the pedestals' feet on it.
    iron.append(slab(-l / 2, l / 2, -1.7, 1.7, 0.0, 0.35, 0.02))
    # The exhaust trunk: wide at its foot, out to the condensers either side, narrowing up into the casing.
    iron.append(side_x([(-d / 2, 0.35), (d / 2, 0.35), (d / 2, 1.5), (r * 0.9, axis_z - 0.6), (-r * 0.9, axis_z - 0.6), (-d / 2, 1.5)], 2 * drum - 0.3))
    for y in (-1.0, 1.0):
        # The flange at each side where a condenser's neck is bolted on.
        iron.append(slab(-drum + 0.05, drum - 0.05, min(y * d / 2, y * (d / 2 - 0.08)), max(y * d / 2, y * (d / 2 - 0.08)), 0.3, 1.6, 0.01))
        for x in (-1.5, -0.75, 0.0, 0.75, 1.5):
            for z in (0.45, 1.45):
                bright.append(move(hexagon(0.06, 0.03, "Y" if y > 0 else "-Y"), (x, y * (d / 2 - 0.08), z)))
        # Stiffening ribs down the trunk's sides.
        for x in (-1.2, 0.0, 1.2):
            iron.append(side_x([(y * (d / 2 - 0.08), 1.5), (y * r * 0.9, axis_z - 0.6), (y * (r * 0.9 - 0.08), axis_z - 0.6), (y * (d / 2 - 0.16), 1.5), (y * (d / 2 - 0.16), 0.35), (y * (d / 2 - 0.08), 0.35)], 0.06, x))
    # The casing: a drum along X, ribbed round, its joint at the axis bolted along both sides.
    iron.append(move(cylinder(r, 2 * drum, 64, "X", 0.03), (-drum, 0.0, axis_z)))
    for x in (-drum + 0.05, -drum / 2, 0.0, drum / 2, drum - 0.11):
        iron.append(move(cylinder(r + 0.05, 0.06, 64, "X", 0.01), (x, 0.0, axis_z)))
    for y in (-1.0, 1.0):
        iron.append(slab(-drum - 0.1, drum + 0.1, min(y * (r - 0.1), y * (r + 0.16)), max(y * (r - 0.1), y * (r + 0.16)), axis_z - 0.06, axis_z + 0.06, 0.01))
        for k in range(15):
            x = -drum + 0.1 + (2 * drum - 0.2) * k / 14
            bright.append(move(hexagon(0.06, 0.04, "Z"), (x, y * (r + 0.07), axis_z + 0.06)))
    # The end covers coned in to the glands, the bearings on their pedestals, the shaft out aft (+X).
    for sign in (-1.0, 1.0):
        cone = lathe([(r, 0.0), (r - 0.05, 0.12), (0.75, 0.45), (0.5, 0.5), (0.0, 0.5)], 48, "X")
        move(cone, matrix=Matrix.Translation((sign * drum, 0.0, axis_z)) @ (Matrix.Identity(4) if sign > 0 else Matrix.Rotation(math.pi, 4, "Z")))
        iron.append(cone)
        px = sign * 2.55
        iron.append(slab(px - 0.2, px + 0.2, -0.75, 0.75, 0.35, axis_z - 0.45, 0.02))
        iron.append(slab(px - 0.24, px + 0.24, -0.85, 0.85, 0.35, 0.5, 0.01))
        iron.append(move(cylinder(0.5, 0.4, 32, "X", 0.02), (px - 0.2, 0.0, axis_z - 0.05)))
        bright.append(move(cylinder(0.52, 0.06, 32, "X", 0.008), (px - 0.03, 0.0, axis_z - 0.05)))
        for k in range(8):
            a = 2 * math.pi * k / 8
            bx = px + 0.2 if sign > 0 else px - 0.24  # on the bearing's outer face
            bright.append(move(hexagon(0.05, 0.04, "X"), (bx, 0.42 * math.cos(a), axis_z - 0.05 + 0.42 * math.sin(a))))
    bright.append(move(cylinder(0.3, l / 2 - 2.55, 32, "X", 0.01), (2.55, 0.0, axis_z - 0.05)))
    bright.append(move(cylinder(0.42, 0.06, 32, "X", 0.008), (l / 2 - 0.08, 0.0, axis_z - 0.05)))
    # The receiver pipes on top, the engines' exhaust coming in, flanged at the box's top.
    for x in (-1.0, 1.0):
        iron.append(move(cylinder(0.55, h - 0.08 - (axis_z + r - 0.3), 40, "Z", 0.0, axis_z + r - 0.3), (x, 0.0, 0.0)))
        iron.append(move(cylinder(0.7, 0.12, 40, "Z", 0.01, axis_z + r - 0.1), (x, 0.0, 0.0)))
        iron.append(move(cylinder(0.7, 0.08, 40, "Z", 0.01, h - 0.08), (x, 0.0, 0.0)))
        for k in range(12):
            a = 2 * math.pi * k / 12
            bright.append(move(hexagon(0.06, 0.03, "Z"), (x + 0.62 * math.cos(a), 0.62 * math.sin(a), axis_z + r + 0.02)))
    # A gauge and a drain valve's wheel on the forward pedestal.
    gauge(-2.55, -0.76, 2.2, 0.14, brass, white, iron)
    bright.append(move(lathe([(0.16, -0.012), (0.18, -0.012), (0.18, 0.012), (0.16, 0.012), (0.16, -0.012)], 24, "-Y"), (-2.55, -0.85, 1.2)))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "White", join(*white), 35.0)
    return owner


def side_x(outline, depth, at=0.0):
    """An outline of (y, z) points drawn out along X, depth long, centred on X = at."""
    bm = bmesh.new()
    near = [bm.verts.new((at - depth / 2, y, z)) for y, z in outline]
    far = [bm.verts.new((at + depth / 2, y, z)) for y, z in outline]
    bm.faces.new(near)
    bm.faces.new(list(reversed(far)))
    for index in range(len(outline)):
        after = (index + 1) % len(outline)
        bm.faces.new((near[index], near[after], far[after], far[index]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def steam_pipe(at):
    owner = part("steam_pipe", at)
    r = STEAM_RADIUS
    mesh(owner, "White", move(cylinder(r, 1.0, 20, "X", 0.01), (-0.5, 0.0, 0.0)), 35.0)
    bands = [move(cylinder(r + 0.006, 0.02, 20, "X"), (x, 0.0, 0.0)) for x in (-0.47, 0.45)]
    mesh(owner, "Iron", join(*bands), 35.0)
    return owner


def steam_flange(at):
    owner = part("steam_flange", at)
    r = STEAM_RADIUS
    iron, bright = [], []
    iron.append(move(cylinder(r * 0.7, 0.2, 16, "X"), (-0.1, 0.0, 0.0)))
    for x in (-0.035, 0.0):
        iron.append(move(cylinder(r * 1.6, 0.035, 24, "X", 0.005), (x, 0.0, 0.0)))
    for k in range(8):
        a = 2 * math.pi * k / 8 + 0.2
        bright.append(move(cylinder(0.012, 0.11, 6, "X"), (-0.055, r * 1.32 * math.cos(a), r * 1.32 * math.sin(a))))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    return owner


def steam_bend(at):
    owner = part("steam_bend", at)
    r = STEAM_RADIUS
    body = lathe([(0.0, -r * 1.25)] + [(r * 1.25 * math.sin(math.pi * k / 8), -r * 1.25 * math.cos(math.pi * k / 8)) for k in range(1, 8)] + [(0.0, r * 1.25)], 20)
    mesh(owner, "Iron", body, 35.0)
    return owner


def steam_valve(at):
    owner = part("steam_valve", at)
    r = STEAM_RADIUS
    iron, bright = [], []
    # The globe body, its flanged ends, the bonnet up over it.
    iron.append(lathe([(0.0, -r * 1.6)] + [(r * 1.6 * math.sin(math.pi * k / 10), -r * 1.6 * math.cos(math.pi * k / 10)) for k in range(1, 10)] + [(0.0, r * 1.6)], 24, "X"))
    iron.append(move(cylinder(r * 0.8, 0.6, 16, "X"), (-0.3, 0.0, 0.0)))
    for x in (-0.3, 0.26):
        iron.append(move(cylinder(r * 1.6, 0.04, 24, "X", 0.005), (x, 0.0, 0.0)))
    iron.append(cylinder(r * 0.95, 0.18, 20, "Z", 0.01, r * 1.3))
    iron.append(cylinder(r * 1.25, 0.04, 20, "Z", 0.005, r * 1.3 + 0.18))
    # The yoke's two arms, the spindle up through it to the handwheel.
    top = r * 1.3 + 0.22
    for y in (-1.0, 1.0):
        iron.append(tube([(0.0, y * r * 0.8, top), (0.0, y * r * 0.6, top + 0.14)], 0.014, 6))
    iron.append(slab(-0.025, 0.025, -r * 0.7, r * 0.7, top + 0.13, top + 0.16, 0.004))
    bright.append(cylinder(0.014, 0.17, 8, "Z", 0.0, top))
    wheel = top + 0.17
    iron.append(move(lathe([(0.13, -0.012), (0.15, -0.012), (0.15, 0.012), (0.13, 0.012), (0.13, -0.012)], 24), (0.0, 0.0, wheel)))
    for k in range(4):
        a = math.pi * k / 2 + 0.4
        iron.append(tube([(0.0, 0.0, wheel), (0.14 * math.cos(a), 0.14 * math.sin(a), wheel)], 0.008, 6))
    bright.append(move(cylinder(0.025, 0.03, 10, "Z"), (0.0, 0.0, wheel - 0.015)))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    return owner


def steam_clip(at):
    owner = part("steam_clip", at)
    r = STEAM_RADIUS
    strap = lathe([(r + 0.004, -0.025), (r + 0.012, -0.025), (r + 0.012, 0.025), (r + 0.004, 0.025), (r + 0.004, -0.025)], 20, "X")
    lug = slab(-0.025, 0.025, -0.02, 0.02, r, r + 0.05, 0.004)
    mesh(owner, "Iron", join(strap, lug), 35.0)
    return owner


def hanger_rod(at):
    owner = part("hanger_rod", at)
    mesh(owner, "Iron", cylinder(0.012, 1.0, 8, "Z"), 35.0)
    return owner


def floor_grating(at):
    owner = part("floor_grating", at)
    top, low = GRATING_PROUD, -0.02
    bars = []
    # The binding bar round its edge, the bearing bars on edge along X between, cross rods over them.
    bars.append(slab(-0.5, 0.5, -0.5, -0.49, low, top))
    bars.append(slab(-0.5, 0.5, 0.49, 0.5, low, top))
    bars.append(slab(-0.5, -0.49, -0.49, 0.49, low, top))
    bars.append(slab(0.49, 0.5, -0.49, 0.49, low, top))
    count = int(round(1.0 / GRATING_PITCH))
    for k in range(1, count):
        y = -0.5 + k * GRATING_PITCH
        bars.append(slab(-0.49, 0.49, y - 0.0025, y + 0.0025, low, top))
    for k in range(1, 10):
        x = -0.5 + k * 0.1
        bars.append(slab(x - 0.004, x + 0.004, -0.49, 0.49, top - 0.008, top - 0.001))
    whole = join(*bars)
    # Nothing under the deck's top is ever seen: drop the faces that look down.
    bmesh.ops.delete(whole, geom=[face for face in whole.faces if face.calc_center_median().z < low + 1e-4], context="FACES")
    mesh(owner, "Iron", whole, 35.0)
    return owner


clear()
stage()
bay = engine_bay((0.0, 0.0, 0.0))
preview(bay, Matrix.Translation((2.0, 0.0, 0.0)))
preview(bay, Matrix.Translation((4.0, 0.0, 0.0)))
engine_controls((-1.0, 0.0, 0.9))
aux_machine((7.0, 0.0, 0.0))
condenser((10.5, 0.0, 0.0))
boiler_shell((0.0, 8.0, 0.0))
front = boiler_front((0.0, 14.0, 0.0))
preview(front, Matrix.Translation((3.0 - FRONT_DEPTH, 8.0, 0.0)) @ Matrix.Rotation(math.pi / 2, 4, "Z"))
boiler_uptake((0.0, 8.0, 4.8))
side_pipe((2.0, -4.0, 2.0))
pipe_flange((4.0, -4.0, 2.0))
pipe_bracket((6.0, -4.0, 2.0))
gauge_board((8.0, -4.0, 0.0))
fire_buckets((10.0, -4.0, 0.0))
coal_face((12.0, -4.0, 0.0))
stoking_tools((14.0, -4.0, 0.0))
lp_turbine((0.0, 22.0, 0.0))
pipe = steam_pipe((10.0, 8.0, 3.0))
preview(pipe, Matrix.Translation((11.0, 8.0, 3.0)))
steam_flange((10.5, 8.0, 3.0))
steam_valve((12.0, 8.0, 3.0))
steam_bend((9.5, 8.0, 3.0))
steam_clip((10.2, 8.0, 3.0))
hanger_rod((10.2, 8.0, 3.0 + STEAM_RADIUS + 0.05))
floor_grating((10.0, 12.0, 0.0))
preview(owner=bpy.data.objects["floor_grating"], matrix=Matrix.Translation((11.0, 12.0, 0.0)))
print(triangles())
