"""Her propeller, built in the live Blender: exec this file there (it reads kit.py beside it).

propeller — a four-bladed bronze screw of 1912 on its boss: blades broad and rounded at the
tip, set at a pitch, their roots on a boss that tapers aft to a cap. Made for the steamer's
(the Godot game's ShipHull: BLADE_REACH 0.75 of blade beyond a boss HUB 0.13 round, each
blade BLADE_CHORD 0.34 wide at BLADE_PITCH 0.45 rad); the game sets it down for any other
ship scaled to her draft (SternGear). Its pivot is the boss's centre; its shaft runs along
-Y, the way a part stands out of a wall, which the game turns to her stern.
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

REACH = 0.75
HUB = 0.13
CHORD = 0.34
PITCH = 0.45
THICK = 0.05
BOSS = HUB * 3.0

ROOT_STEPS = 10
ACROSS_STEPS = 8


def blade(turn):
    """One blade: a thin, cambered sheet from the boss out to a rounded tip, its section a
    flattened ellipse, widest two thirds out, pitched about its own axis."""
    bm = bmesh.new()
    rows = []
    for step in range(ROOT_STEPS + 1):
        t = step / ROOT_STEPS
        r = HUB * 0.9 + (REACH + HUB * 0.1) * t
        # Widest two thirds out, rounded to its tip.
        width = CHORD * (0.55 + 0.6 * math.sin(math.pi * min(1.0, t * 0.75 + 0.1)) ) * math.sqrt(max(0.0, 1.0 - t ** 6))
        width = max(width, 0.004)
        thick = THICK * (1.0 - 0.75 * t)
        row = []
        for k in range(ACROSS_STEPS * 2):
            a = 2.0 * math.pi * k / (ACROSS_STEPS * 2)
            u = 0.5 * width * math.cos(a)
            v = 0.5 * thick * math.sin(a) + 0.02 * (1.0 - (2.0 * u / max(width, 1e-6)) ** 2) * (1.0 - t)
            # u across the blade (around the shaft), v along the shaft: pitched.
            x = u * math.cos(PITCH) - v * math.sin(PITCH)
            y = u * math.sin(PITCH) + v * math.cos(PITCH)
            row.append(bm.verts.new((x, y, r)))
        rows.append(row)
    n = ACROSS_STEPS * 2
    for low, high in zip(rows, rows[1:]):
        for k in range(n):
            bm.faces.new((low[k], low[(k + 1) % n], high[(k + 1) % n], high[k]))
    bm.faces.new(list(reversed(rows[0])))
    bm.faces.new(rows[-1])
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(turn, 3, "Y"))
    return bm


def propeller(at):
    owner = part("propeller", at)
    pieces = [blade(2.0 * math.pi * (k + 0.5) / 4.0) for k in range(4)]
    # The boss: round forward where the shaft comes in, tapering aft (-Y) to a cap.
    boss = lathe([(0.0, BOSS * 0.5), (HUB * 0.8, BOSS * 0.5), (HUB, BOSS * 0.3), (HUB, -BOSS * 0.15),
                  (HUB * 0.7, -BOSS * 0.45), (HUB * 0.25, -BOSS * 0.62), (0.0, -BOSS * 0.66)], 24)
    bmesh.ops.rotate(boss, verts=boss.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(-math.pi * 0.5, 3, "X"))
    mesh(owner, "Brass", join(boss, *pieces), 40.0)
    return owner


clear()
stage()
propeller((0.0, 0.0, 1.0))
print(triangles())
