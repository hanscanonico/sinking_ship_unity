"""What a mast of hers carries, built in the live Blender: exec this file there (it reads kit.py beside it).

The mast itself is her data's cylinder, drawn from it; these dress it, each made for a mast
RADIUS round and set down for any other mast scaled across to its radius.

mast_crosstree — near the head: two trestle trees bolted either side, two crosstrees laid
athwart over them fore and aft of the mast, an iron strap over each pair of ends, an iron
brace up to each arm from under it, and the mast's band over it all. Its pivot is on the
mast's axis at the trestle trees' foot; its arms lie along X (athwart), REACH past the
mast's side; nothing of it rises more than RISE over its pivot or drops more than DROP.

masthead_light — the steaming light on the mast's fore face under the crosstree: a
shelf, a brass lantern with its lens, a hood over it. Its pivot is on the mast's face at
its shelf's foot; it stands out of the mast toward -Y, its lens's middle LENS_OUT out and
LENS_UP up.

mast_cleat — a belaying cleat on the mast's face over its foot. Its pivot on the face,
standing out toward -Y, its horns along Z.
"""

import math
import os

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

RADIUS = 0.2
REACH = 1.1
RISE = 0.36
DROP = 0.6

LENS_OUT = 0.15
LENS_UP = 0.13
LENS_RADIUS = 0.1


def mast_crosstree(at):
    owner = part("mast_crosstree", at)
    wood, iron = [], []
    trestle_long, trestle_deep, trestle_thick = RADIUS + 0.28, 0.14, 0.08
    # The trestle trees run fore and aft (Y) either side of the mast (X).
    for side in (-1.0, 1.0):
        x = side * (RADIUS - 0.01 + trestle_thick * 0.5)
        wood.append(box((trestle_thick, 2 * trestle_long, trestle_deep), (x, 0.0, trestle_deep * 0.5), 0.008))
        for y in (-trestle_long + 0.08, trestle_long - 0.08):
            iron.append(move(cylinder(0.016, 0.012, 10, "X", 0.0, 0.0), (x + side * trestle_thick * 0.5 - (0.012 if side < 0 else 0.0), y, trestle_deep * 0.5)))
    # The crosstrees athwart over them, fore and aft of the mast.
    spar = 0.11
    span = RADIUS + REACH - 0.03
    for y in (-(RADIUS + 0.12), RADIUS + 0.12):
        wood.append(box((2 * span, spar, spar), (0.0, y, trestle_deep + spar * 0.5), 0.01))
    # The straps over the ends, the shrouds' eyes under them, and the braces up to the arms.
    end = RADIUS + REACH
    for side in (-1.0, 1.0):
        iron.append(box((0.06, 2 * (RADIUS + 0.12) + spar + 0.02, spar + 0.02), (side * (end - 0.03), 0.0, trestle_deep + spar * 0.5), 0.004))
        for y in (-(RADIUS + 0.12), RADIUS + 0.12):
            iron.append(move(lathe([(0.0, 0.0), (0.03, 0.0), (0.03, 0.008), (0.012, 0.008), (0.012, -0.05), (0.0, -0.05)], 10), (side * (end - 0.1), y, trestle_deep)))
        brace = [Vector((side * (RADIUS + 0.01), 0.0, -DROP + 0.03)), Vector((side * (end - 0.25), 0.0, trestle_deep - 0.01))]
        iron.append(tube(brace, 0.018, 8))
    # The band round the mast over it all, and the one the braces meet at.
    iron.append(lathe([(RADIUS - 0.005, 0.29), (RADIUS + 0.018, 0.29), (RADIUS + 0.022, 0.295), (RADIUS + 0.022, 0.355), (RADIUS + 0.018, 0.36), (RADIUS - 0.005, 0.36)], 24))
    iron.append(lathe([(RADIUS - 0.005, -DROP), (RADIUS + 0.02, -DROP), (RADIUS + 0.02, -DROP + 0.06), (RADIUS - 0.005, -DROP + 0.06)], 24))
    mesh(owner, "Wood", join(*wood), 40.0)
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def masthead_light(at):
    owner = part("masthead_light", at)
    iron, brass = [], []
    # The shelf out of the mast, on two knees.
    iron.append(box((0.24, 0.26, 0.02), (0.0, -0.13, 0.01), 0.003))
    for x in (-0.09, 0.09):
        iron.append(prism([(0.0, 0.0), (0.0, -0.12), (0.2, 0.0)], 0.012, "X"))
        move(iron[-1], (x, 0.0, 0.0))
        iron[-1] = move(iron[-1], matrix=__import__("mathutils").Matrix.Rotation(math.pi * 0.5, 4, "X"))
    # The lantern: a brass body round its lens, a hood and a chimney.
    middle = Vector((0.0, -LENS_OUT, LENS_UP))
    brass.append(move(cylinder(LENS_RADIUS + 0.012, 0.03, 16, "Z", 0.004, 0.0), (middle.x, middle.y, 0.02)))
    brass.append(move(lathe([(0.0, 0.0), (LENS_RADIUS + 0.02, 0.0), (LENS_RADIUS + 0.02, 0.012), (0.04, 0.07), (0.03, 0.07), (0.03, 0.12), (0.04, 0.125), (0.0, 0.13)], 16), (middle.x, middle.y, LENS_UP + 0.07)))
    for angle in (0.0, 120.0, 240.0):
        a = math.radians(angle + 90.0)
        brass.append(move(cylinder(0.008, 0.14, 6, "Z", 0.0, 0.0), (middle.x + (LENS_RADIUS + 0.008) * math.cos(a), middle.y + (LENS_RADIUS + 0.008) * math.sin(a), 0.05)))
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Brass", join(*brass), 40.0)
    glass = move(cylinder(LENS_RADIUS, 0.14, 16, "Z", 0.0, 0.0), (middle.x, middle.y, LENS_UP - 0.07))
    mesh(owner, "Glow", glass, 60.0)
    return owner


def mast_cleat(at):
    owner = part("mast_cleat", at)
    horn = 0.15
    out = 0.075
    body = []
    body.append(box((0.05, out, 0.08), (0.0, -out * 0.5, 0.0), 0.01))
    line = [Vector((0.0, -out + 0.02, -horn)), Vector((0.0, -out - 0.005, -horn * 0.5)), Vector((0.0, -out - 0.01, 0.0)),
            Vector((0.0, -out - 0.005, horn * 0.5)), Vector((0.0, -out + 0.02, horn))]
    body.append(tube(line, 0.018, 8))
    mesh(owner, "Iron", join(*body), 40.0)
    return owner


clear()
stage()
mast_crosstree((0.0, 0.0, 0.0))
masthead_light((1.0, 0.0, 0.0))
mast_cleat((2.0, 0.0, 0.0))
print(triangles())
