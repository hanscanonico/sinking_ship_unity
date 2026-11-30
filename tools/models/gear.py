"""Her deck gear, built in the live Blender: exec this file there (it reads kit.py beside it).

Each part dresses one blocker her data names for a piece of her gear or a part of one (the
Godot game's DeckFurniture.GEAR and DeckGear.PARTS; Assets/Game/GearFittings.cs says which
blocker is which part): the game sets it down on the blocker's foot, scaled along each axis
to the blocker's box, so its sides stand where the box's do and its top is the box's. A
part is made to the size most of her blockers of its kind have, given beside it here (L
along X, D along Y, H up Z; a round part's radius R), its pivot on the deck under the middle
of its footprint; a part with a front faces -Y, and a long one lies along X.

  capstan_bed      a warping capstan's round bedplate, its pawl rim and bolts (R 0.8125, H 0.125)
  capstan_barrel   its barrel over it, whelped and waisted under its drumhead, the bar
                   holes round the head and a brass cap (R 0.5, H 0.8125)
  gear_bedplate    a windlass's, a winch's or a cable holder's cast bedplate: a flanged
                   plate on its ribs (2.0 by 2.0, 0.25)
  steam_cylinder   an upright steam cylinder, lagged and banded, its valve chest to -Y and
                   its cover bolted (R 0.5, H 0.9375)
  windlass_case    the steam windlass's gearing between its cylinders: its gear case, its
                   main shaft along X and a cable lifter at each end under its brake band
                   (3.125 by 2.8125, 0.9375)
  winch_frame      the steam winch's gearing: two side frames, its barrel along X between
                   them, a spur wheel and a warping end outboard of each (2.4375 by 2.25, 1.0)
  wildcat          a cable holder's wildcat: a sprocket wheel about an upright spindle, its
                   brake drum and its cap (R 0.875, H 0.5)
  electric_winch   an electric cargo winch on its bedplate: its motor cased at one end, its
                   gear case, its barrel and a warping end along X (1.875 by 0.875, 1.0)
  crane_pedestal   an electric crane's pedestal: a tapered steel column on a flanged foot
                   under its slewing ring (R 0.4375, H 1.0)
  crane_house      its machinery house, which slews on it: plated, round-roofed, its jib's
                   heel lugs on its front (-Y), a door and a window on its sides (1.5 by 1.5, 1.5)
  crane_jib        its jib lowered level, a lattice of angle iron, its heel at -X and its head
                   sheave at +X (7.0 by 0.5, 0.375)
  crutch_post      the post its jib rests on, a plain steel pillar (R 0.1875, H 1.0); drawn
                   out to its height under its head
  crutch_head      the crutch the jib lies in, on the post's top (R 0.1875, H 0.25)
  docking_wheel    the docking bridge's steering wheel on its pedestal, the wheel on the
                   pedestal's front (-Y) (0.75 by 0.625, 1.25)
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=2):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def bolts(radius, at_z, count, size=0.025, start=0.0):
    """Hexagon bolt heads in a ring on a face at a height."""
    made = []
    for index in range(count):
        angle = start + 2.0 * math.pi * index / count
        made.append(move(hexagon(size, size * 0.6, "Z"), (radius * math.cos(angle), radius * math.sin(angle), at_z)))
    return made


def capstan_bed(at):
    owner = part("capstan_bed", at)
    r, h = 0.8125, 0.125
    iron = [lathe([(0.0, 0.0), (r, 0.0), (r, 0.04), (r - 0.03, 0.06), (r - 0.12, 0.07), (0.56, 0.09),
                   (0.56, h), (0.0, h)], 48)]
    # The pawl rim: teeth round the barrel's foot for its pawls to drop into.
    for index in range(24):
        angle = 2.0 * math.pi * index / 24
        tooth = prism([(-0.025, 0.0), (0.025, 0.0), (0.025, 0.03)], 0.06, "-Y")
        move(tooth, matrix=Matrix.Rotation(angle, 4, "Z") @ Matrix.Translation((0.0, 0.47, h - 0.03)))
        iron.append(tooth)
    iron += bolts(r - 0.08, 0.04, 12, 0.035)
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def capstan_barrel(at):
    owner = part("capstan_barrel", at)
    r, h = 0.5, 0.8125
    waist = 0.3
    iron = []
    iron.append(lathe([(0.0, 0.0), (0.44, 0.0), (0.44, 0.06), (0.36, 0.09), (waist, 0.32), (waist, 0.42),
                       (0.34, 0.56), (0.36, 0.58), (0.0, 0.58)], 32))
    # The whelps: ribs down the barrel that bite the hawser.
    for index in range(8):
        angle = 2.0 * math.pi * index / 8
        rib = side_x([(0.28, 0.07), (0.43, 0.08), (0.37, 0.32), (0.37, 0.42), (0.41, 0.56), (0.28, 0.58)], 0.05)
        move(rib, matrix=Matrix.Rotation(angle, 4, "Z"))
        iron.append(rib)
    # The drumhead, its bar holes square in its rim.
    head = lathe([(0.0, 0.58), (r - 0.02, 0.58), (r, 0.6), (r, 0.74), (r - 0.02, 0.76), (0.3, 0.77), (0.0, 0.77)], 40)
    iron.append(head)
    dark = []
    for index in range(10):
        angle = 2.0 * math.pi * index / 10
        hole = slab(-0.035, 0.035, -0.012, 0.0, 0.62, 0.71)
        move(hole, matrix=Matrix.Rotation(angle, 4, "Z") @ Matrix.Translation((0.0, -r + 0.0115, 0.0)))
        dark.append(hole)
    brass = lathe([(0.0, 0.77), (0.24, 0.77), (0.24, 0.79), (0.18, 0.805), (0.0, h)], 32)
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Bore", join(*dark), 40.0)
    mesh(owner, "Brass", brass, 40.0)
    return owner


def gear_bedplate(at):
    owner = part("gear_bedplate", at)
    l, d, h = 2.0, 2.0, 0.25
    iron = [slab(-l / 2, l / 2, -d / 2, d / 2, 0.0, 0.05, 0.01),
            slab(-l / 2 + 0.06, l / 2 - 0.06, -d / 2 + 0.06, d / 2 - 0.06, 0.05, h - 0.03, 0.01),
            slab(-l / 2 + 0.04, l / 2 - 0.04, -d / 2 + 0.04, d / 2 - 0.04, h - 0.03, h, 0.008)]
    # Ribs down its sides under the top's lip.
    for x in (-0.6, -0.2, 0.2, 0.6):
        for y in (-1.0, 1.0):
            iron.append(slab(x - 0.02, x + 0.02, y * (d / 2 - 0.06) - (0.04 if y > 0 else 0.0), y * (d / 2 - 0.06) + (0.0 if y > 0 else 0.04), 0.05, h - 0.03))
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def steam_cylinder(at):
    owner = part("steam_cylinder", at)
    r, h = 0.5, 0.9375
    body = 0.36
    iron = [lathe([(0.0, 0.0), (body + 0.06, 0.0), (body + 0.06, 0.05), (body, 0.06), (body, h - 0.12),
                   (body + 0.05, h - 0.11), (body + 0.05, h - 0.07), (body - 0.02, h - 0.06), (0.12, h - 0.02), (0.0, h - 0.02)], 32)]
    iron += bolts(body + 0.025, h - 0.07, 12, 0.03)
    for z in (0.3, 0.55):
        iron.append(lathe([(body, z), (body + 0.012, z), (body + 0.012, z + 0.03), (body, z + 0.03)], 32))
    # The valve chest on its front, its spindle up out of its gland.
    iron.append(slab(-0.17, 0.17, -r, -body + 0.03, 0.12, h - 0.2, 0.02))
    iron.append(slab(-0.2, 0.2, -r + 0.0, -body + 0.03, h - 0.24, h - 0.2, 0.008))
    iron.append(move(cylinder(0.04, 0.12, 12, "Z", 0.005, 0.0), (0.0, -r + 0.08, h - 0.2)))
    brass = [move(cylinder(0.015, 0.1, 8, "Z", 0.0, 0.0), (0.0, -r + 0.08, h - 0.1)),
             move(cylinder(0.06, 0.015, 16, "Z", 0.004, 0.0), (0.0, 0.0, h - 0.02))]
    # The steam pipe in at its back.
    iron.append(tube([(0.0, body - 0.02, h - 0.2), (0.0, r - 0.06, h - 0.2), (0.0, r - 0.06, 0.06)], 0.045, 12))
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Brass", join(*brass), 40.0)
    return owner


def lifter(at_x, radius, width, iron, at_z):
    """A cable lifter about a shaft along X: a wheel of whelps to take the cable's links, with flanges."""
    wheel = lathe([(0.0, 0.0), (radius, 0.0), (radius, 0.03), (radius * 0.78, 0.06), (radius * 0.78, width - 0.06),
                   (radius, width - 0.03), (radius, width), (0.0, width)], 28, "X")
    iron.append(move(wheel, (at_x - width / 2, 0.0, at_z)))
    for index in range(7):
        angle = 2.0 * math.pi * index / 7
        snug = box((width - 0.12, 0.08, radius * 0.16), (at_x, 0.0, radius * 0.86), 0.01)
        move(snug, matrix=Matrix.Translation((0.0, 0.0, at_z)) @ Matrix.Rotation(angle, 4, "X"))
        iron.append(snug)


def windlass_case(at):
    owner = part("windlass_case", at)
    l, d, h = 3.125, 2.8125, 0.9375
    shaft_z = 0.5
    iron, dark = [], []
    # The gear case, its round hood over the main wheel.
    iron.append(slab(-0.75, 0.75, -0.9, 0.9, 0.0, 0.55, 0.02))
    hood = lathe([(0.0, -0.75), (0.42, -0.75), (0.42, 0.75), (0.0, 0.75)], 28, "X")
    move(hood, (0.0, 0.0, shaft_z))
    iron.append(hood)
    iron.append(slab(-0.78, 0.78, -1.39, 1.39, 0.0, 0.05, 0.01))
    # The brackets out fore and aft to the sole's ends, bracing the case.
    for y in (-1.0, 1.0):
        for x in (-0.5, 0.5):
            iron.append(move(side_x([(y * 0.9, 0.05), (y * 1.36, 0.05), (y * 1.36, 0.12), (y * 0.9, 0.5)], 0.05), (x, 0.0, 0.0)))
    # The main shaft along X, in a bearing at each end.
    iron.append(move(cylinder(0.08, l - 0.1, 16, "X", 0.01, 0.0), (-(l - 0.1) / 2, 0.0, shaft_z)))
    for x in (-1.0, 1.0):
        iron.append(slab(x * 1.0 - 0.1, x * 1.0 + 0.1, -0.25, 0.25, 0.0, shaft_z, 0.015))
        iron.append(move(cylinder(0.14, 0.2, 16, "X", 0.01, 0.0), (x * 1.0 - 0.1, 0.0, shaft_z)))
    # A cable lifter outboard of each bearing, a brake band round its drum.
    for x in (-1.0, 1.0):
        lifter(x * 1.34, 0.42, 0.34, iron, shaft_z)
        dark.append(move(lathe([(0.0, 0.0), (0.34, 0.0), (0.34, 0.06), (0.0, 0.06)], 28, "X"), (x * 1.135 - 0.03, 0.0, shaft_z)))
        dark.append(move(lathe([(0.34, -0.005), (0.355, -0.005), (0.355, 0.065), (0.34, 0.065)], 28, "X"), (x * 1.135 - 0.03, 0.0, shaft_z)))
    # The pinion's shafts over the case, out to the cylinders' cranks.
    iron.append(move(cylinder(0.06, l - 0.2, 12, "X", 0.0, 0.0), (-(l - 0.2) / 2, -0.62, 0.78)))
    for x in (-1.0, 1.0):
        iron.append(move(cylinder(0.16, 0.08, 16, "X", 0.01, 0.0), (x * 1.3 - 0.04, -0.62, 0.78)))
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Plate", join(*dark), 40.0)
    return owner


def winch_frame(at):
    owner = part("winch_frame", at)
    l, d, h = 2.4375, 2.25, 1.0
    barrel_z = 0.5
    iron = []
    # The side frames: cast plates across the winch, holding the shafts.
    for x in (-0.75, 0.75):
        frame = side_x([(-1.0, 0.0), (1.0, 0.0), (1.0, 0.08), (0.85, 0.12), (0.7, 0.75), (0.2, 0.95), (-0.5, 0.95), (-0.85, 0.6), (-0.9, 0.12), (-1.0, 0.08)], 0.06)
        move(frame, (x, 0.0, 0.0))
        iron.append(frame)
    # Stays between them.
    for y, z in ((-0.9, 0.08), (0.9, 0.08), (0.6, 0.85), (-0.7, 0.75)):
        iron.append(move(cylinder(0.025, 1.5, 8, "X", 0.0, 0.0), (-0.75, y, z)))
    # The barrel between the frames, flanged at its ends.
    iron.append(move(lathe([(0.0, 0.0), (0.38, 0.0), (0.38, 0.04), (0.26, 0.08), (0.26, 1.18), (0.38, 1.22), (0.38, 1.26),
                            (0.0, 1.26)], 28, "X"), (-0.63, -0.1, barrel_z)))
    # The main shaft through, a warping end outboard of each frame.
    iron.append(move(cylinder(0.06, l - 0.06, 12, "X", 0.0, 0.0), (-(l - 0.06) / 2, -0.1, barrel_z)))
    for x in (-1.0, 1.0):
        end = lathe([(0.0, 0.0), (0.24, 0.0), (0.24, 0.03), (0.16, 0.1), (0.15, 0.27), (0.22, 0.33), (0.22, 0.36), (0.0, 0.36)], 24, "X")
        if x < 0:
            move(end, matrix=Matrix.Rotation(math.pi, 4, "Z"))
        iron.append(move(end, (x * 0.8, -0.1, barrel_z)))
    # The spur wheel inside the left frame, and its pinion's shaft forward.
    iron.append(move(cylinder(0.44, 0.07, 36, "X", 0.01, 0.0), (-0.7, -0.1, barrel_z)))
    iron.append(move(cylinder(0.04, l - 0.3, 12, "X", 0.0, 0.0), (-(l - 0.3) / 2, 0.55, 0.62)))
    iron.append(move(cylinder(0.14, 0.06, 20, "X", 0.0, 0.0), (-0.68, 0.55, 0.62)))
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def wildcat(at):
    owner = part("wildcat", at)
    r, h = 0.875, 0.5
    iron = []
    # The brake drum on the bedplate, the sprocket wheel over it, the cap over that.
    iron.append(lathe([(0.0, 0.0), (0.7, 0.0), (0.72, 0.02), (0.72, 0.14), (0.7, 0.16), (0.0, 0.16)], 40))
    iron.append(lathe([(0.0, 0.16), (r - 0.04, 0.16), (r, 0.19), (r, 0.22), (0.62, 0.25), (0.62, 0.33), (r, 0.36), (r, 0.39),
                       (r - 0.04, 0.42), (0.0, 0.42)], 48))
    for index in range(6):
        angle = 2.0 * math.pi * index / 6
        whelp = box((0.1, 0.24, 0.1), (0.0, 0.7, 0.29), 0.012)
        move(whelp, matrix=Matrix.Rotation(angle, 4, "Z"))
        iron.append(whelp)
    iron.append(lathe([(0.0, 0.42), (0.3, 0.42), (0.3, 0.46), (0.2, 0.49), (0.0, h)], 32))
    dark = [lathe([(0.725, 0.03), (0.735, 0.03), (0.735, 0.13), (0.725, 0.13)], 40)]
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Plate", join(*dark), 40.0)
    return owner


def electric_winch(at):
    owner = part("electric_winch", at)
    l, d, h = 1.875, 0.875, 1.0
    iron, white, brass = [], [], []
    iron.append(slab(-l / 2, l / 2, -d / 2, d / 2, 0.0, 0.08, 0.01))
    axis_z = 0.55
    # The motor, cased, at -X.
    white.append(move(lathe([(0.0, 0.0), (0.3, 0.0), (0.33, 0.03), (0.33, 0.55), (0.3, 0.58), (0.0, 0.58)], 32, "X"), (-l / 2 + 0.02, 0.0, axis_z)))
    white.append(slab(-l / 2 + 0.06, -l / 2 + 0.56, -0.28, 0.28, 0.08, axis_z - 0.2, 0.02))
    for index in range(4):
        white.append(move(cylinder(0.34, 0.02, 32, "X", 0.0, 0.0), (-l / 2 + 0.1 + index * 0.13, 0.0, axis_z)))
    brass.append(slab(-l / 2 + 0.2, -l / 2 + 0.36, -0.335, -0.33, axis_z - 0.06, axis_z + 0.04))
    # The gear case in the middle, the barrel and the warping end along +X.
    iron.append(slab(-0.3, 0.0, -0.4, 0.4, 0.08, 0.9, 0.04))
    iron.append(move(lathe([(0.0, 0.0), (0.38, 0.0), (0.4, 0.02), (0.4, 0.28), (0.38, 0.3), (0.0, 0.3)], 32, "X"), (-0.3, 0.0, axis_z)))
    iron.append(move(lathe([(0.0, 0.0), (0.32, 0.0), (0.32, 0.03), (0.22, 0.06), (0.22, 0.54), (0.32, 0.57), (0.32, 0.6), (0.0, 0.6)], 28, "X"), (0.02, 0.0, axis_z)))
    iron.append(move(lathe([(0.0, 0.0), (0.17, 0.0), (0.13, 0.08), (0.12, 0.2), (0.18, 0.24), (0.18, 0.26), (0.0, 0.26)], 24, "X"), (0.66, 0.0, axis_z)))
    iron.append(slab(0.6, 0.66, -0.3, 0.3, 0.08, axis_z + 0.05, 0.01))
    # The controller beside the motor.
    iron.append(slab(-l / 2 + 0.6, -l / 2 + 0.66 + 0.0, -d / 2, -d / 2 + 0.05, 0.08, 0.3))
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "White", join(*white), 40.0)
    mesh(owner, "Brass", join(*brass), 40.0)
    return owner


def crane_pedestal(at):
    owner = part("crane_pedestal", at)
    r, h = 0.4375, 1.0
    iron = [lathe([(0.0, 0.0), (r, 0.0), (r, 0.04), (0.33, 0.06), (0.3, 0.12), (0.26, h - 0.1), (0.32, h - 0.08),
                   (0.32, h - 0.04), (r, h - 0.04), (r, h), (0.0, h)], 36)]
    iron += bolts(r - 0.05, 0.04, 10, 0.03)
    iron += bolts(r - 0.04, h - 0.015, 14, 0.025)
    mesh(owner, "White", join(*iron), 40.0)
    return owner


def crane_house(at):
    owner = part("crane_house", at)
    s = 1.5
    half = s / 2
    side = half - 0.03
    front = -half + 0.12
    white, iron, dark, brass = [], [], [], []
    wall = s - 0.35
    white.append(slab(-side, side, front, half, 0.0, wall, 0.02))
    # The roof curved fore and aft over it.
    roof = []
    steps = 10
    for k in range(steps + 1):
        a = math.pi * k / steps
        roof.append(((front + half) / 2 - (half - front) / 2 * math.cos(a), wall + 0.35 * math.sin(a)))
    white.append(side_x(roof, 2 * side))
    # A band round its foot.
    iron.append(slab(-side - 0.012, side + 0.012, front - 0.012, half, 0.0, 0.08))
    # The heel lugs on its front, the jib's pin through them, and the hoist rope's lead.
    for x in (-0.22, 0.22):
        white.append(slab(x - 0.03, x + 0.03, -half, front, 0.38, 0.85, 0.008))
    iron.append(move(cylinder(0.035, 0.6, 12, "X", 0.0, 0.0), (-0.3, -half + 0.05, 0.6)))
    iron.append(slab(-0.12, 0.12, front - 0.03, front, wall - 0.2, wall - 0.05, 0.01))
    # A window each side, a door on its starboard side.
    for x_sign in (-1.0, 1.0):
        dark.append(slab(x_sign * (side + 0.002) - 0.002, x_sign * (side + 0.002) + 0.002, -0.35, -0.05, 0.75, 1.0))
        brass.append(slab(x_sign * (side + 0.004) - 0.004, x_sign * (side + 0.004) + 0.004, -0.37, -0.03, 0.73, 0.75))
        brass.append(slab(x_sign * (side + 0.004) - 0.004, x_sign * (side + 0.004) + 0.004, -0.37, -0.03, 1.0, 1.02))
    white.append(slab(side, side + 0.012, 0.05, 0.65, 0.09, 1.05, 0.004))
    brass.append(move(cylinder(0.015, 0.02, 10, "X", 0.0, 0.0), (side + 0.012, 0.12, 0.6)))
    mesh(owner, "White", join(*white), 30.0)
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Dark", join(*dark), 40.0)
    mesh(owner, "Brass", join(*brass), 40.0)
    return owner


def side_x(outline, depth):
    """An outline of (y, z) points drawn out along X, depth long, centred on X = 0."""
    bm = bmesh.new()
    near = [bm.verts.new((-depth / 2, y, z)) for y, z in outline]
    far = [bm.verts.new((depth / 2, y, z)) for y, z in outline]
    bm.faces.new(near)
    bm.faces.new(list(reversed(far)))
    count = len(outline)
    for index in range(count):
        after = (index + 1) % count
        bm.faces.new((near[index], near[after], far[after], far[index]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def angle_bar(start, end, leg=0.05, thick=0.008, up=Vector((0.0, 0.0, 1.0)), out=Vector((0.0, 1.0, 0.0))):
    """An angle iron between two points: one leg along up, one along out."""
    start, end = Vector(start), Vector(end)
    along = end - start
    length = along.length
    bm = join(box((length, thick, leg), (length / 2, thick / 2, leg / 2)),
              box((length, leg, thick), (length / 2, leg / 2, thick / 2)))
    x = along.normalized()
    z = (up - x * up.dot(x)).normalized()
    y = z.cross(x)
    if y.dot(out) < 0:
        y = -y
    frame = Matrix(((x.x, y.x, z.x, start.x), (x.y, y.y, z.y, start.y), (x.z, y.z, z.z, start.z), (0, 0, 0, 1)))
    return move(bm, matrix=frame)


def crane_jib(at):
    owner = part("crane_jib", at)
    l, w, h = 7.0, 0.5, 0.375
    x0, x1 = -l / 2, l / 2
    iron = []
    leg = 0.06
    # Four chords of angle iron, their legs turned in.
    for y in (-1.0, 1.0):
        for z in (0.0, 1.0):
            ys = y * (w / 2 - 0.035)
            zs = 0.02 + z * (h - 0.07)
            start = Vector((x0 + 0.35, ys, zs))
            end = Vector((x1 - 0.3, ys * 0.7, zs))
            iron.append(angle_bar(start, end, leg, 0.008, Vector((0.0, 0.0, -1.0 if z else 1.0)), Vector((0.0, -y, 0.0))))
    # The lacing between them in zigzags down each side and over the top and bottom.
    bays = 12
    for k in range(bays):
        xa = x0 + 0.35 + (l - 0.65) * k / bays
        xb = x0 + 0.35 + (l - 0.65) * (k + 1) / bays
        taper_a = 1.0 - 0.3 * (k / bays)
        taper_b = 1.0 - 0.3 * ((k + 1) / bays)
        for y in (-1.0, 1.0):
            ya, yb = y * (w / 2 - 0.035) * taper_a, y * (w / 2 - 0.035) * taper_b
            low, high = (0.05, h - 0.05) if k % 2 == 0 else (h - 0.05, 0.05)
            iron.append(tube([(xa, ya, low), (xb, yb, high)], 0.012, 6))
        for z in (0.04, h - 0.04):
            ya, yb = (w / 2 - 0.04) * taper_a, (w / 2 - 0.04) * taper_b
            iron.append(tube([(xa, -ya if k % 2 else ya, z), (xb, yb if k % 2 else -yb, z)], 0.01, 6))
    # The heel: two plates round its pin; the head: two plates round the sheave.
    for y in (-1.0, 1.0):
        iron.append(prism([(x0, 0.03), (x0 + 0.45, 0.0), (x0 + 0.45, h), (x0 + 0.05, h - 0.05)], 0.02, "-Y"))
        move(iron[-1], (0.0, y * (w / 2 - 0.02), 0.0))
        iron.append(prism([(x1 - 0.4, 0.02), (x1 - 0.08, 0.06), (x1, h * 0.5), (x1 - 0.08, h - 0.02), (x1 - 0.4, h - 0.02)], 0.02, "-Y"))
        move(iron[-1], (0.0, y * 0.13, 0.0))
    iron.append(move(cylinder(0.04, w, 12, "Y", 0.0, 0.0), (x0 + 0.12, -w / 2, h * 0.45)))
    iron.append(move(lathe([(0.0, 0.0), (0.15, 0.0), (0.15, 0.02), (0.12, 0.04), (0.12, 0.1), (0.15, 0.12), (0.15, 0.14), (0.0, 0.14)], 24, "Y"), (x1 - 0.17, -0.07, h * 0.5)))
    iron.append(move(cylinder(0.025, 0.3, 10, "Y", 0.0, 0.0), (x1 - 0.17, -0.15, h * 0.5)))
    # The hook hanging under its head, the runner rope up to its sheave.
    canvas = [tube([(x1 - 0.17, 0.0, h * 0.5 - 0.13), (x1 - 0.17, 0.0, 0.05)], 0.011, 6)]
    iron.append(move(lathe([(0.0, 0.0), (0.05, 0.01), (0.06, 0.06), (0.04, 0.09), (0.0, 0.1)], 12), (x1 - 0.17, 0.0, 0.0)))
    mesh(owner, "White", join(*iron), 40.0)
    mesh(owner, "Canvas", join(*canvas), 40.0)
    return owner


def crutch_post(at):
    owner = part("crutch_post", at)
    r, h = 0.1875, 1.0
    iron = [lathe([(0.0, 0.0), (r, 0.0), (r, 0.03), (0.12, 0.05), (0.11, 0.08), (0.11, h), (0.0, h)], 24)]
    mesh(owner, "White", join(*iron), 40.0)
    return owner


def crutch_head(at):
    owner = part("crutch_head", at)
    r, h = 0.1875, 0.25
    iron = [lathe([(0.0, 0.0), (0.11, 0.0), (0.14, 0.04), (0.14, 0.07), (0.0, 0.07)], 20)]
    # The crutch: a saddle with a horn either side the jib lies between.
    iron.append(slab(-0.18, 0.18, -0.1, 0.1, 0.07, 0.11, 0.01))
    for y in (-1.0, 1.0):
        iron.append(slab(-0.16, 0.16, y * 0.16 - 0.025, y * 0.16 + 0.025, 0.07, h, 0.01))
    mesh(owner, "White", join(*iron), 40.0)
    return owner


def docking_wheel(at):
    owner = part("docking_wheel", at)
    l, d, h = 0.75, 0.625, 1.25
    brass, wood, iron = [], [], []
    # The pedestal: a fluted column on a square foot, its head housing the gear.
    brass.append(slab(-0.2, 0.2, -0.16, 0.2, 0.0, 0.05, 0.01))
    brass.append(lathe([(0.0, 0.05), (0.13, 0.05), (0.1, 0.12), (0.08, 0.2), (0.08, 0.7), (0.11, 0.76), (0.0, 0.76)], 20))
    brass.append(slab(-0.13, 0.13, -0.17, 0.17, 0.76, 0.98, 0.03))
    brass.append(lathe([(0.0, 0.0), (0.12, 0.0), (0.12, 0.05), (0.0, 0.06)], 20))
    move(brass[-1], (0.0, 0.0, 0.98))
    # The axle out of its front to the wheel's hub.
    axle_z = 0.86
    wheel_r = 0.34
    hub_y = -d / 2 + 0.06
    iron.append(move(cylinder(0.025, 0.17 - 0.06 + 0.0, 12, "-Y", 0.0, 0.0), (0.0, -0.17, axle_z)))
    brass.append(move(cylinder(0.06, 0.09, 16, "-Y", 0.008, 0.0), (0.0, hub_y + 0.045, axle_z)))
    # The wheel: a rim of teak, spokes out past it to their handles.
    rim = [Vector((wheel_r * 0.82 * math.cos(a), hub_y, axle_z + wheel_r * 0.82 * math.sin(a))) for a in (2.0 * math.pi * k / 40 for k in range(40))]
    wood.append(tube(rim, 0.025, 10, closed=True))
    for k in range(8):
        a = 2.0 * math.pi * k / 8 + math.pi / 8
        out = Vector((math.cos(a), 0.0, math.sin(a)))
        centre = Vector((0.0, hub_y, axle_z))
        wood.append(tube([centre + out * 0.05, centre + out * (wheel_r - 0.07)], 0.014, 8))
        handle = lathe([(0.0, 0.0), (0.02, 0.0), (0.025, 0.02), (0.018, 0.05), (0.022, 0.065), (0.0, 0.075)], 10)
        frame = Matrix.Translation(centre + out * (wheel_r - 0.075)) @ Vector((0.0, 0.0, 1.0)).rotation_difference(out).to_matrix().to_4x4()
        wood.append(move(handle, matrix=frame))
    # The brass ring round the hub's face.
    brass.append(tube([Vector((0.1 * math.cos(a), hub_y - 0.003, axle_z + 0.1 * math.sin(a))) for a in (2.0 * math.pi * k / 24 for k in range(24))], 0.01, 8, closed=True))
    mesh(owner, "Brass", join(*brass), 40.0)
    mesh(owner, "Wood", join(*wood), 40.0)
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


clear()
stage()
capstan_bed((0.0, 0.0, 0.0))
capstan_barrel((0.0, 0.0, 0.125))
gear_bedplate((3.0, 0.0, 0.0))
steam_cylinder((2.5, 0.0, 0.25))
windlass_case((7.0, 0.0, 0.0))
winch_frame((11.0, 0.0, 0.0))
wildcat((14.0, 0.0, 0.0))
electric_winch((17.0, 0.0, 0.0))
crane_pedestal((0.0, 6.0, 0.0))
crane_house((0.0, 6.0, 1.0))
crane_jib((4.25, 5.25 - 0.25 + 0.25, 2.125))
crutch_post((7.8, 5.25, 0.0))
crutch_head((7.8, 5.25, 2.125 - 0.25))
docking_wheel((12.0, 6.0, 0.0))
print(triangles())
