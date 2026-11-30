"""Her rigging, built in the live Blender: exec this file there (it reads kit.py beside it).

Each part is a line of her rigging drawn between two points the game works out from her
data (Assets/Game/RigFittings.cs, the Godot game's DeckWorks.rigging): its pivot at the
line's first end, the line along +X a metre long, set down drawn out to its length and
across to its thickness; what is at its ends is modelled at its end.

  rig_rope        a laid rope of hemp or manila, LINE_RADIUS round: a halyard, a runner
  rig_wire        a wire rope, LINE_RADIUS round, tarred dark: a stay, a topping lift, an aerial's wire
  derrick_boom    a cargo derrick's boom of pitch pine, BOOM_RADIUS round at its middle and
                  tapered to its ends, an iron band and eye at its heel and its head
  hook_block      the runner's hook block: a cheeked block over its hook, HOOK_TALL long
                  down -X from its pivot, BLOCK_RADIUS round
  gooseneck_band  the band a boom heels on, round the mast, BAND_TALL tall along +X, its
                  lug out toward -Y; made for a mast BAND_RADIUS round
  aerial_spreader the wireless aerial's spreader: a spar athwart a masthead, its wires'
                  insulators hung under it at their places
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

LINE_RADIUS = 0.0125
BOOM_RADIUS = 0.07
HOOK_TALL = 0.25
BLOCK_RADIUS = 0.06
BAND_TALL = 0.16
BAND_RADIUS = 0.2
SPREADER_RADIUS = 0.04


def rig_rope(at):
    owner = part("rig_rope", at)
    # Three strands laid up about the line, so it reads as rope where the eye is near.
    strands = []
    for k in range(3):
        points = []
        for step in range(25):
            t = step / 24
            a = 2.0 * math.pi * (k / 3.0 + t * 4.0)
            points.append((t, LINE_RADIUS * 0.42 * math.cos(a), LINE_RADIUS * 0.42 * math.sin(a)))
        strands.append(tube(points, LINE_RADIUS * 0.6, 6))
    mesh(owner, "Canvas", join(*strands), 60.0)
    return owner


def rig_wire(at):
    owner = part("rig_wire", at)
    mesh(owner, "Iron", cylinder(LINE_RADIUS, 1.0, 8, "X", 0.0, 0.0), 60.0)
    return owner


def derrick_boom(at):
    owner = part("derrick_boom", at)
    profile = [(0.0, 0.0)]
    for step in range(11):
        t = step / 10
        profile.append((BOOM_RADIUS * (0.72 + 0.28 * math.sin(math.pi * t)), t))
    profile.append((0.0, 1.0))
    wood = lathe(profile, 16, "X")
    iron = []
    for t in (0.03, 0.97):
        iron.append(move(cylinder(BOOM_RADIUS * 0.8, 0.04, 16, "X", 0.0, 0.0), (t - 0.02, 0.0, 0.0)))
    mesh(owner, "Wood", wood, 40.0)
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def hook_block(at):
    owner = part("hook_block", at)
    iron = []
    # The block's shell, its sheave inside between two cheeks, along -X under the pivot.
    iron.append(move(lathe([(0.0, -0.02), (BLOCK_RADIUS, -0.02), (BLOCK_RADIUS, 0.02), (0.0, 0.02)], 16, "Y"), (-BLOCK_RADIUS, 0.0, 0.0)))
    iron.append(box((0.03, 0.05, 0.03), (-0.015, 0.0, 0.0)))
    # The hook under it.
    iron.append(tube([(-2 * BLOCK_RADIUS, 0.0, 0.0), (-HOOK_TALL + 0.05, 0.0, 0.0), (-HOOK_TALL + 0.01, 0.0, 0.02),
                      (-HOOK_TALL, 0.0, 0.045), (-HOOK_TALL + 0.02, 0.0, 0.07), (-HOOK_TALL + 0.05, 0.0, 0.07)], 0.012, 8))
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def gooseneck_band(at):
    owner = part("gooseneck_band", at)
    iron = [move(lathe([(BAND_RADIUS - 0.004, 0.0), (BAND_RADIUS + 0.02, 0.0), (BAND_RADIUS + 0.025, 0.01),
                        (BAND_RADIUS + 0.025, BAND_TALL - 0.01), (BAND_RADIUS + 0.02, BAND_TALL), (BAND_RADIUS - 0.004, BAND_TALL)], 24, "X"), (0.0, 0.0, 0.0))]
    iron.append(box((0.1, 0.06, 0.05), (BAND_TALL * 0.5, -BAND_RADIUS - 0.05, 0.0), 0.006))
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def aerial_spreader(at):
    owner = part("aerial_spreader", at)
    wood = [cylinder(SPREADER_RADIUS, 1.0, 12, "X", 0.006, 0.0)]
    white = []
    for t in (0.1, 0.37, 0.63, 0.9):
        white.append(move(lathe([(0.0, 0.0), (0.018, 0.0), (0.022, 0.015), (0.014, 0.03), (0.02, 0.045), (0.012, 0.06), (0.0, 0.06)], 10, "-Z"), (t, 0.0, -SPREADER_RADIUS)))
    mesh(owner, "Wood", join(*wood), 40.0)
    mesh(owner, "White", join(*white), 40.0)
    return owner


clear()
stage()
rig_rope((0.0, 0.0, 1.0))
rig_wire((0.0, 0.3, 1.0))
derrick_boom((0.0, 0.8, 1.0))
hook_block((1.5, 0.0, 1.0))
gooseneck_band((2.0, 0.0, 1.0))
aerial_spreader((2.5, 0.0, 1.0))
print(triangles())
