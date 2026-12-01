"""What a ship under sail carries aloft, built in the live Blender: exec this file there (it reads kit.py beside it).

The game sets each down from her data (Assets/Game/SailRig.cs): her masts are her data's
cylinders, drawn with her body; these dress them as a barque's. A part laid along a spar or
a line has its pivot at one end and runs along +X a metre, set down drawn out to its length
and across to its thickness (RigFittings.Place); its up (+Z) is kept up.

  yard         a square yard, steel painted black, YARD_RADIUS round at its slings and
               tapered to its yardarms, a band at each arm, its footrope slung under it
  furled_sail  a square sail furled on its yard: a bunt of canvas FURL_RADIUS round at its
               middle, thinning to its ends, its gaskets drawing it in at even spaces;
               centred on its axis, which the game lays on top of the yard
  mast_top     the top at a lower masthead: a platform of boards round the mast, rounded
               forward and square aft, on its trestle and cross trees, an iron rim round
               it and a rail along its after edge. Its pivot on the mast's axis at the
               trestle trees' foot; forward is -Y, athwart X; made for a mast
               MAST_RADIUS round
  deadeyes     a shroud's foot: a pair of deadeyes rove with their lanyard, DEADEYE_SPAN
               long along +X from the channel up the shroud, the chain plate's eye under
               the lower one
  channel      the channel a mast's shrouds spread from: a plank on her side, a metre
               along +X, CHANNEL_OUT out of it toward -Y, its top at the pivot
"""

import math
import os

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

YARD_RADIUS = 0.1
FURL_RADIUS = 0.16
MAST_RADIUS = 0.2
TOP_HALF = 1.25
TOP_FORE = 1.0
TOP_AFT = 0.7
TOP_FOOT = 0.16
DEADEYE_SPAN = 0.5
CHANNEL_OUT = 0.35


def yard(at):
    owner = part("yard", at)
    profile = [(0.0, 0.0)]
    for step in range(13):
        t = step / 12
        profile.append((YARD_RADIUS * (0.55 + 0.45 * math.sin(math.pi * t)), t))
    profile.append((0.0, 1.0))
    iron = [lathe(profile, 10, "X")]
    for t in (0.015, 0.985):
        iron.append(move(cylinder(YARD_RADIUS * 0.62, 0.012, 10, "X", 0.0, 0.0), (t - 0.006, 0.0, 0.0)))
    # The footrope, slung from near each arm under the yard.
    points = []
    for step in range(17):
        t = 0.04 + 0.92 * step / 16
        points.append((t, 0.05, -YARD_RADIUS - 0.25 - 0.45 * math.sin(math.pi * (t - 0.04) / 0.92)))
    iron.append(tube(points, 0.012, 5))
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def furled_sail(at):
    owner = part("furled_sail", at)
    profile = [(0.0, 0.0)]
    steps = 48
    for step in range(steps + 1):
        t = step / steps
        swell = 0.35 + 0.65 * math.sin(math.pi * t) ** 0.6
        # A gasket every twelfth: drawn in where it is passed round.
        gasket = 1.0 - 0.14 * max(0.0, math.cos(2.0 * math.pi * t * 12.0)) ** 8
        profile.append((FURL_RADIUS * swell * gasket, t))
    profile.append((0.0, 1.0))
    canvas = lathe(profile, 10, "X")
    # Folded flatter than round, and a little lumpy along its length.
    for vert in canvas.verts:
        x, y, z = vert.co
        vert.co = Vector((x, y * 1.15, z * 0.85 * (1.0 + 0.06 * math.sin(x * 37.0 + y * 9.0))))
    mesh(owner, "Canvas", canvas, 70.0)
    return owner


def mast_top(at):
    owner = part("mast_top", at)
    wood, iron = [], []
    deck = TOP_FOOT + 0.08
    # Its outline: square aft (+Y), rounded forward (-Y).
    outline = [(-TOP_HALF, TOP_AFT), (TOP_HALF, TOP_AFT)]
    for step in range(25):
        a = math.radians(-180.0 * step / 24)
        outline.append((TOP_HALF * math.cos(a), TOP_FORE * math.sin(a)))
    # Boards in four pieces round the lubber's hole about the mast.
    hole = MAST_RADIUS + 0.12
    wood.append(box((2 * TOP_HALF, TOP_AFT - hole, 0.06), (0.0, (TOP_AFT + hole) * 0.5, deck - 0.03), 0.005))
    for side in (-1.0, 1.0):
        wood.append(box((TOP_HALF - hole, 2 * hole, 0.06), (side * (TOP_HALF + hole) * 0.5, 0.0, deck - 0.03), 0.005))
    fore = []
    for x, y in outline[2:]:
        fore.append((x, min(y, -hole)))
    front = prism([(x, y) for x, y in fore], 0.06, "Z")
    wood.append(move(front, (0.0, 0.0, deck - 0.03)))
    # The rim round its edge.
    rim = [Vector((x, y, deck)) for x, y in outline] + [Vector((outline[0][0], outline[0][1], deck))]
    iron.append(tube(rim, 0.025, 6))
    # Trestle trees fore and aft either side of the mast, cross trees athwart under the boards.
    for side in (-1.0, 1.0):
        wood.append(box((0.1, TOP_FORE + TOP_AFT, TOP_FOOT), (side * (MAST_RADIUS + 0.05), (TOP_AFT - TOP_FORE) * 0.5, TOP_FOOT * 0.5), 0.008))
    for y in (-0.65, -0.2, 0.35):
        wood.append(box((2 * TOP_HALF * (0.75 if y < -0.5 else 0.97), 0.1, 0.08), (0.0, y, TOP_FOOT - 0.04), 0.006))
    # A rail along its after edge on four stanchions.
    for x in (-TOP_HALF + 0.05, -0.4, 0.4, TOP_HALF - 0.05):
        iron.append(move(cylinder(0.018, 0.62, 8, "Z", 0.0, 0.0), (x, TOP_AFT - 0.04, deck)))
    iron.append(move(cylinder(0.024, 2 * TOP_HALF - 0.1, 8, "X", 0.0, 0.0), (-TOP_HALF + 0.05, TOP_AFT - 0.04, deck + 0.62)))
    # The band at the masthead it sits under.
    iron.append(lathe([(MAST_RADIUS - 0.005, -0.12), (MAST_RADIUS + 0.025, -0.12), (MAST_RADIUS + 0.025, 0.0), (MAST_RADIUS - 0.005, 0.0)], 24))
    mesh(owner, "Wood", join(*wood), 40.0)
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def deadeyes(at):
    owner = part("deadeyes", at)
    wood, iron = [], []
    radius = 0.085
    low, high = 0.1, 0.38
    for x in (low, high):
        eye = lathe([(0.0, -0.035), (radius - 0.01, -0.035), (radius, -0.02), (radius, 0.02), (radius - 0.01, 0.035), (0.0, 0.035)], 14, "Y")
        wood.append(move(eye, (x, 0.0, 0.0)))
        iron.append(move(lathe([(radius + 0.004, -0.012), (radius + 0.014, -0.012), (radius + 0.014, 0.012), (radius + 0.004, 0.012)], 14, "Y"), (x, 0.0, 0.0)))
    # The lanyard rove between them through three holes each.
    for z in (-0.045, 0.0, 0.045):
        iron.append(tube([(low + 0.04, 0.0, z), (high - 0.04, 0.0, z * 0.9)], 0.009, 5))
    # The chain plate's eye down to the channel, and the shroud turned in round the upper one.
    iron.append(tube([(0.0, 0.0, 0.0), (low - radius, 0.0, 0.0)], 0.015, 6))
    iron.append(tube([(high + radius, 0.0, 0.0), (DEADEYE_SPAN, 0.0, 0.0)], 0.016, 6))
    mesh(owner, "Wood", join(*wood), 40.0)
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def channel(at):
    owner = part("channel", at)
    plank = box((1.0, CHANNEL_OUT, 0.09), (0.5, -CHANNEL_OUT * 0.5, -0.045), 0.01)
    mesh(owner, "Iron", plank, 40.0)
    return owner


clear()
stage()
yard((0.0, 0.0, 3.0))
furled_sail((0.0, 0.0, 3.0 + YARD_RADIUS + FURL_RADIUS * 0.7))
mast_top((2.5, 0.0, 0.0))
deadeyes((5.0, 0.0, 0.0))
channel((5.0, 1.0, 0.0))
print(triangles())
