"""Her holds and lower spaces, built in the live Blender: exec this file there (it reads kit.py beside it).

What dresses a hold, a tank, her shaft tunnel, her steering gear, her chain locker and a
ferry's vehicle deck (the Godot game's CargoHold, LowerSpaces and VehicleDeck; Assets/Game/
HoldFittings.cs places each). A part that dresses a box of her data is set down on the box's
foot, scaled along each axis to the box, so its sides stand where the box's do and its top
is the box's; a part on a wall has the wall's face as Y = 0 and stands out of it toward -Y
no deeper than given; a part on a deck lies on Z = 0. Sizes beside each (L along X, D along
Y, H up Z).

  hold_frame       a frame up a hull side: an angle bar, its flange on the plating (0.1 wide,
                   0.06 out, 1.0 high): drawn out to the deckhead
  hold_stringer    a stringer along a hull side (1.0 long, 0.09 out, 0.14 high): drawn out along it
  cargo_rack       a rack over head height: a board on two knees, stowed with sacks and a
                   lashed crate under a cargo net (1.8 long, 0.55 out; the board's top at
                   RACK_SHELF over its foot, the stowage RACK_STOW over that)
  shaft_run        her propeller shaft in its run: the shaft along X, its axis SHAFT_AXIS
                   under the top, between guards with lips over it (1.0 by 0.45, 0.85): drawn
                   out along it
  plummer_block    a plummer block under the shaft, its cap round it (0.35 by 0.45, 0.85)
  shaft_coupling   a coupling's flanges, bolted, round the shaft (its axis at the pivot)
  steering_engine  the steering engine: its casing, twin cylinders, a handwheel on its
                   forward face (+X), and on its top the rudder's head and its quadrant
                   (0.8 by 1.6, 1.25)
  chain_bin        a chain locker's bin, plated, its cable hanging down its face (-Y) inside
                   its box (2.6 by 0.45, 3.0)
  tank_body        a tank on its seating, riveted, its manhole on its face (-Y) (2.0 by 2.0, 1.5)
  lane_line        a vehicle deck's lane line, yellow paint (1.0 long, 0.1 wide): drawn out along it
  lashing_point    a lashing point let into the deck (radius 0.06)
  stiffener        a stiffener up a vehicle deck's side (0.06 wide, 0.07 out, 1.0 high): drawn out
  hose_box         a fire hose box, red, a white plate on it (0.6 wide, 0.75 high, 0.1 out; its
                   foot on Z = 0)
  notice_smoking   NO SMOKING in red on a white enamel plate rimmed red (its middle at the pivot)
  notice_at_sea    PASSENGERS MUST NOT REMAIN / ON THE CAR DECK AT SEA, in black, likewise
"""

import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

RACK_SHELF = 0.0
RACK_STOW = 0.4
SHAFT_RADIUS = 0.16
SHAFT_AXIS = 0.22
LETTER = 0.1


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=2):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def bar(a, b, width, depth, y):
    """A flat bar from (x, z) to (x, z) on a face, width across it, standing depth out from y."""
    a, b = Vector((a[0], 0.0, a[1])), Vector((b[0], 0.0, b[1]))
    run = b - a
    length = run.length
    bm = box((length + width, depth, width), (0.0, 0.0, 0.0))
    angle = math.atan2(run.z, run.x)
    centre = (a + b) / 2
    move(bm, matrix=Matrix.Translation((centre.x, y - depth / 2, centre.z)) @ Matrix.Rotation(-angle, 4, "Y"))
    return bm


def hold_frame(at):
    owner = part("hold_frame", at)
    iron = [slab(-0.05, 0.05, -0.012, 0.0, 0.0, 1.0), slab(-0.008, 0.008, -0.06, -0.012, 0.0, 1.0)]
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def hold_stringer(at):
    owner = part("hold_stringer", at)
    iron = [slab(-0.5, 0.5, -0.012, 0.0, -0.07, 0.07), slab(-0.5, 0.5, -0.09, 0.0, -0.008, 0.008)]
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def crate(x, y, z, side, height, tread, canvas, iron):
    """A stowed crate of pale pine, battened round, roped over its lid."""
    tread.append(slab(x - side / 2, x + side / 2, y - side / 2, y + side / 2, z, z + height, 0.006))
    for k in (0.15, 0.85):
        tread.append(slab(x - side / 2 - 0.008, x + side / 2 + 0.008, y - side / 2 - 0.008, y + side / 2 + 0.008,
                          z + height * k - 0.025, z + height * k + 0.025, 0.003))
    canvas.append(slab(x - 0.012, x + 0.012, y - side / 2 - 0.012, y + side / 2 + 0.012, z + height - 0.002, z + height + 0.012))
    canvas.append(slab(x - side / 2 - 0.012, x + side / 2 + 0.012, y - 0.012, y + 0.012, z + height - 0.002, z + height + 0.014))


def sack(x, y, z, size, lean, canvas):
    bm = box(size, (0.0, 0.0, 0.0), min(size) * 0.35, 3)
    move(bm, matrix=Matrix.Translation((x, y, z + size[2] / 2)) @ Matrix.Rotation(lean, 4, "Z"))
    canvas.append(bm)


def cargo_rack(at):
    owner = part("cargo_rack", at)
    l, d = 1.8, 0.55
    iron, tread, canvas = [], [], []
    # The board, its knees down to the plating.
    tread.append(slab(-l / 2, l / 2, -d, 0.0, RACK_SHELF - 0.04, RACK_SHELF, 0.004))
    for x in (-l / 2 + 0.15, l / 2 - 0.15):
        iron.append(tube([(x, -0.03, RACK_SHELF - 0.22), (x, -d + 0.08, RACK_SHELF - 0.05)], 0.025, 6))
        iron.append(slab(x - 0.04, x + 0.04, -0.012, 0.0, RACK_SHELF - 0.33, RACK_SHELF - 0.04, 0.003))
    # Sacks, a crate, sacks.
    for x, lean in ((-0.6, 0.15), (0.6, -0.1)):
        sack(x, -d / 2, RACK_SHELF, (0.44, 0.34, 0.19), lean, canvas)
        sack(x + 0.03, -d / 2, RACK_SHELF + 0.17, (0.44, 0.34, 0.19), -lean, canvas)
    crate(0.0, -d / 2, RACK_SHELF, 0.46, 0.36, tread, canvas, iron)
    # The net over it, from the plating over the stowage to the board's edge.
    cell = 0.17
    top = RACK_SHELF + RACK_STOW
    for k in range(int(l / cell) + 1):
        x = -l / 2 + k * cell
        canvas.append(tube([(x, -0.01, top), (x, -d + 0.03, top - 0.05), (x, -d + 0.02, RACK_SHELF + 0.02)], 0.006, 4, caps=False))
    for z in (RACK_SHELF + 0.1, RACK_SHELF + 0.24, RACK_SHELF + 0.36):
        canvas.append(tube([(-l / 2, -d + 0.025, z), (l / 2, -d + 0.025, z)], 0.006, 4, caps=False))
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Tread", join(*tread), 40.0)
    mesh(owner, "Canvas", join(*canvas), 60.0)
    return owner


def shaft_run(at):
    owner = part("shaft_run", at)
    l, d, h = 1.0, 0.45, 0.85
    bright, iron = [], []
    axis = h - SHAFT_AXIS
    bright.append(move(cylinder(SHAFT_RADIUS, l, 24, "X"), (-l / 2, 0.0, axis)))
    for y in (-1.0, 1.0):
        iron.append(slab(-l / 2, l / 2, min(y * d / 2, y * (d / 2 - 0.01)), max(y * d / 2, y * (d / 2 - 0.01)), 0.15, h))
        iron.append(slab(-l / 2, l / 2, min(y * d / 2, y * (d / 2 - 0.06)), max(y * d / 2, y * (d / 2 - 0.06)), h - 0.012, h))
    mesh(owner, "Bright", join(*bright), 35.0)
    mesh(owner, "Iron", join(*iron), 35.0)
    return owner


def plummer_block(at):
    owner = part("plummer_block", at)
    l, d, h = 0.35, 0.45, 0.85
    axis = h - SHAFT_AXIS
    iron, bright = [], []
    half = SHAFT_RADIUS + 0.05
    iron.append(slab(-l / 2, l / 2, -d / 2 + 0.02, d / 2 - 0.02, 0.0, 0.05, 0.005))
    iron.append(slab(-l / 2 + 0.03, l / 2 - 0.03, -half, half, 0.05, axis, 0.01))
    iron.append(move(cylinder(half, l - 0.06, 20, "X", 0.008), (-l / 2 + 0.03, 0.0, axis)))
    for y in (-1.0, 1.0):
        bright.append(move(hexagon(0.035, 0.03, "Z"), (0.0, y * (half - 0.02), axis + half * 0.6)))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    return owner


def shaft_coupling(at):
    owner = part("shaft_coupling", at)
    bright = [move(cylinder(0.2, 0.05, 28, "X", 0.006), (-0.05, 0.0, 0.0)), move(cylinder(0.2, 0.05, 28, "X", 0.006), (0.0, 0.0, 0.0))]
    for k in range(8):
        a = 2 * math.pi * k / 8
        bright.append(move(cylinder(0.018, 0.14, 6, "X"), (-0.07, 0.17 * math.cos(a), 0.17 * math.sin(a))))
    mesh(owner, "Bright", join(*bright), 35.0)
    return owner


def steering_engine(at):
    owner = part("steering_engine", at)
    l, d, h = 0.8, 1.6, 1.25
    iron, bright, brass = [], [], []
    case_top = h - 0.3
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, 0.0, 0.08, 0.006))
    iron.append(slab(-l / 2 + 0.03, l / 2 - 0.03, -d / 2 + 0.03, d / 2 - 0.03, 0.08, case_top, 0.015))
    # Twin cylinders lying across her on the casing's sides.
    for y0 in (-d / 2 + 0.03, d / 2 - 0.53):
        iron.append(move(cylinder(0.14, 0.5, 18, "Y", 0.01), (0.05, y0, case_top - 0.25)))
    # A handwheel on its forward face (+X).
    wx, wz = l / 2 - 0.01, 0.55
    rim = lathe([(0.15, -0.012), (0.17, -0.012), (0.17, 0.012), (0.15, 0.012), (0.15, -0.012)], 24, "X")
    move(rim, (wx - 0.03, 0.0, wz))
    brass.append(rim)
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.4
        bright.append(tube([(wx - 0.03, 0.0, wz), (wx - 0.03, 0.15 * math.cos(a), wz + 0.15 * math.sin(a))], 0.01, 6))
    # The rudder's head near its after end, the quadrant keyed to it, swinging over the casing.
    sx = -l / 2 + 0.25
    iron.append(move(cylinder(0.11, h - case_top, 16, "Z", 0.01, case_top), (sx, 0.0, 0.0)))
    fan = [(sx, 0.0)]
    for k in range(9):
        a = -math.pi / 4 + (math.pi / 2) * k / 8
        fan.append((sx + 0.48 * math.cos(a), 0.48 * math.sin(a)))
    bm = bmesh.new()
    low = [bm.verts.new((x, y, h - 0.12)) for x, y in fan]
    high = [bm.verts.new((x, y, h - 0.07)) for x, y in fan]
    bm.faces.new(list(reversed(low)))
    bm.faces.new(high)
    for k in range(len(fan)):
        n = (k + 1) % len(fan)
        bm.faces.new((low[k], low[n], high[n], high[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    iron.append(bm)
    bright.append(move(cylinder(0.13, 0.03, 16, "Z", 0.005, h - 0.03), (sx, 0.0, 0.0)))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    return owner


def chain_bin(at):
    owner = part("chain_bin", at)
    l, d, h = 2.6, 0.45, 3.0
    iron, dark = [], []
    recess = 0.13
    iron.append(slab(-l / 2, l / 2, -d / 2 + recess, d / 2, 0.0, h, 0.01))
    for x in (-l / 2 + 0.03, l / 2 - 0.03):
        iron.append(slab(x - 0.03, x + 0.03, -d / 2, -d / 2 + recess, 0.0, h, 0.006))
    iron.append(slab(-l / 2, l / 2, -d / 2, -d / 2 + recess, h - 0.06, h, 0.006))
    # Its cables, link turned on link, down its face from the pipes overhead.
    link, wire = 0.1, 0.02
    for share in (0.3, 0.7):
        x = -l / 2 + l * share
        z = h - 0.1
        k = 0
        while z > 0.4:
            turned = k % 2 == 1
            ring = lathe([(link * 0.5 - wire, -wire / 2), (link * 0.5, -wire / 2), (link * 0.5, wire / 2), (link * 0.5 - wire, wire / 2), (link * 0.5 - wire, -wire / 2)], 6,
                         "X" if turned else "Y")
            move(ring, matrix=Matrix.Translation((x, -d / 2 + recess - 0.06, z)) @ Matrix.Diagonal((1.0, 1.0, 1.4, 1.0)))
            dark.append(ring)
            z -= link * 0.8
            k += 1
    mesh(owner, "Iron", join(*iron, *dark), 35.0)
    return owner


def tank_body(at):
    owner = part("tank_body", at)
    l, d, h = 2.0, 2.0, 1.5
    iron, bright = [], []
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, 0.0, 0.1, 0.006))
    iron.append(slab(-l / 2 + 0.02, l / 2 - 0.02, -d / 2 + 0.02, d / 2 - 0.02, 0.1, h, 0.02))
    for z in (0.1 + (h - 0.1) / 3, 0.1 + 2 * (h - 0.1) / 3):
        iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, z - 0.02, z + 0.02, 0.004))
    for x in (-l / 2 + l / 3, -l / 2 + 2 * l / 3):
        iron.append(slab(x - 0.02, x + 0.02, -d / 2, d / 2, 0.1, h, 0.004))
    iron.append(move(lathe([(0.0, 0.0), (0.25, 0.0), (0.25, 0.015), (0.0, 0.015)], 20, "-Y"), (0.0, -d / 2 + 0.02, h * 0.45)))
    for k in range(10):
        a = 2 * math.pi * k / 10
        bright.append(move(hexagon(0.03, 0.012, "-Y"), (0.22 * math.cos(a), -d / 2 + 0.005, h * 0.45 + 0.22 * math.sin(a))))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Bright", join(*bright), 35.0)
    return owner


def lane_line(at):
    owner = part("lane_line", at)
    mesh(owner, "Lane", slab(-0.5, 0.5, -0.05, 0.05, 0.0, 0.004), 35.0)
    return owner


def lashing_point(at):
    owner = part("lashing_point", at)
    iron = [cylinder(0.06, 0.004, 12, "Z", 0.0, 0.0)]
    iron.append(slab(-0.035, 0.035, -0.008, 0.008, 0.004, 0.014, 0.003))
    mesh(owner, "Iron", join(*iron), 35.0)
    return owner


def stiffener(at):
    owner = part("stiffener", at)
    mesh(owner, "Iron", join(slab(-0.03, 0.03, -0.012, 0.0, 0.0, 1.0), slab(-0.007, 0.007, -0.07, -0.012, 0.0, 1.0)), 40.0)
    return owner


def hose_box(at):
    owner = part("hose_box", at)
    red, white, brass = [], [], []
    red.append(slab(-0.3, 0.3, -0.1, 0.0, 0.0, 0.75, 0.01))
    white.append(slab(-0.2, 0.2, -0.102, -0.098, 0.5, 0.62))
    brass.append(slab(0.22, 0.26, -0.115, -0.1, 0.3, 0.42, 0.004))
    mesh(owner, "Signal", join(*red), 35.0)
    mesh(owner, "White", join(*white), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    return owner


# A plain stencil alphabet of strokes on a grid 4 wide and 6 high: each letter a list of strokes,
# each stroke a line of grid points. Drawn here as flat bars, not from any font.
STROKES = {
    "A": [[(0, 0), (0, 4), (2, 6), (4, 4), (4, 0)], [(0, 3), (4, 3)]],
    "C": [[(4, 5), (3, 6), (1, 6), (0, 5), (0, 1), (1, 0), (3, 0), (4, 1)]],
    "D": [[(0, 0), (0, 6), (3, 6), (4, 5), (4, 1), (3, 0), (0, 0)]],
    "E": [[(4, 6), (0, 6), (0, 0), (4, 0)], [(0, 3), (3, 3)]],
    "G": [[(4, 5), (3, 6), (1, 6), (0, 5), (0, 1), (1, 0), (3, 0), (4, 1), (4, 3), (2, 3)]],
    "H": [[(0, 0), (0, 6)], [(4, 0), (4, 6)], [(0, 3), (4, 3)]],
    "I": [[(2, 0), (2, 6)], [(1, 6), (3, 6)], [(1, 0), (3, 0)]],
    "K": [[(0, 0), (0, 6)], [(4, 6), (0, 2)], [(1, 3), (4, 0)]],
    "M": [[(0, 0), (0, 6), (2, 3), (4, 6), (4, 0)]],
    "N": [[(0, 0), (0, 6), (4, 0), (4, 6)]],
    "O": [[(1, 0), (0, 1), (0, 5), (1, 6), (3, 6), (4, 5), (4, 1), (3, 0), (1, 0)]],
    "P": [[(0, 0), (0, 6), (3, 6), (4, 5), (4, 4), (3, 3), (0, 3)]],
    "R": [[(0, 0), (0, 6), (3, 6), (4, 5), (4, 4), (3, 3), (0, 3)], [(2, 3), (4, 0)]],
    "S": [[(4, 5), (3, 6), (1, 6), (0, 5), (0, 4), (1, 3), (3, 3), (4, 2), (4, 1), (3, 0), (1, 0), (0, 1)]],
    "T": [[(0, 6), (4, 6)], [(2, 6), (2, 0)]],
    "U": [[(0, 6), (0, 1), (1, 0), (3, 0), (4, 1), (4, 6)]],
}


def lettering(lines, height, y):
    """Lines of capitals centred on (0, 0), each letter height high, as flat bars out to y."""
    unit = height / 6.0
    width = unit * 0.9
    advance = unit * 6.0
    made = []
    for row, text in enumerate(lines):
        z0 = (len(lines) / 2.0 - row - 1) * height * 1.6 + height * 0.3
        x0 = -(len(text) * advance - unit * 2) / 2.0
        for index, char in enumerate(text):
            for stroke in STROKES.get(char, []):
                for a, b in zip(stroke, stroke[1:]):
                    pa = (x0 + index * advance + a[0] * unit, z0 + a[1] * unit)
                    pb = (x0 + index * advance + b[0] * unit, z0 + b[1] * unit)
                    made.append(bar(pa, pb, width, 0.002, y))
    return made


def notice(name, lines, ink, height):
    owner = part(name, (0.0, 0.0, 0.0))
    longest = max(len(text) for text in lines)
    unit = height / 6.0
    half_w = (longest * unit * 6.0 - unit * 2) / 2.0 + 0.08
    half_h = (len(lines) * height * 1.6 - height * 0.6) / 2.0 + 0.06
    rim, white = [], []
    rim.append(slab(-half_w - 0.025, half_w + 0.025, -0.01, 0.0, -half_h - 0.025, half_h + 0.025, 0.004))
    white.append(slab(-half_w, half_w, -0.014, -0.01, -half_h, half_h))
    letters = lettering(lines, height, -0.014)
    mesh(owner, "Signal", join(*rim, *(letters if ink == "Signal" else [])), 35.0)
    mesh(owner, "White", join(*white), 35.0)
    if ink != "Signal":
        mesh(owner, ink, join(*letters), 35.0)
    return owner


clear()
stage()
hold_frame((0.0, 0.0, 0.0))
hold_stringer((0.6, 0.0, 0.5))
cargo_rack((2.5, 0.0, 1.9))
shaft = shaft_run((5.0, 0.0, 0.0))
plummer_block((5.0, 0.0, 0.0))
shaft_coupling((5.5, 0.0, 0.85 - SHAFT_AXIS))
steering_engine((7.5, 0.0, 0.0))
chain_bin((10.0, 0.0, 0.0))
tank_body((13.0, 0.0, 0.0))
lane_line((0.0, -3.0, 0.0))
lashing_point((1.0, -3.0, 0.0))
stiffener((2.0, -3.0, 0.0))
hose_box((3.0, -3.0, 0.0))
smoking = notice("notice_smoking", ["NO SMOKING"], "Signal", LETTER * 1.6)
smoking.location = (5.0, -3.0, 1.0)
at_sea = notice("notice_at_sea", ["PASSENGERS MUST NOT REMAIN", "ON THE CAR DECK AT SEA"], "Iron", LETTER * 0.8)
at_sea.location = (9.0, -3.0, 1.0)
print(triangles())
