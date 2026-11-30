"""What she is moored and anchored by, built in the live Blender: exec this file there (it reads kit.py beside it).

Laid on the open deck at her ends by rules on her data (Assets/Game/EndDeck.cs, the Godot
game's EndDeck; Assets/Game/MooringFittings.cs, its MooringGear and ShipFittings' ground
tackle), none of it in her data's blockers: so all of it lies under a step over its deck,
where bodies walk, as the Godot game's does. Each pivot is on the deck.

  mooring_bitts  a pair of cast-iron bitts on their base plate, the two posts along X,
                 their heads flared under a cap (0.84 by 0.3, BITTS_TALL)
  rope_coil      a coil of mooring line flaked down in turns on the deck, its end led off
                 toward +X (0.81 by 0.59, 0.14), the coil's middle at the pivot
  deck_pipe      the mouth of a hawse or spurling pipe: a cast-iron flange bolted to the
                 deck round its dark bore, its lip and the eye its cover's chain is
                 shackled to (radius PIPE_RADIUS, PIPE_RISE tall); scaled across for a
                 smaller one
  chain_cable    a fathom of studded anchor cable lying on the deck along X, CHAIN_LENGTH
                 long from its pivot, its links flat and on edge by turns, each LINK long;
                 so many laid end to end make a cable, the last drawn short
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

BITTS_TALL = 0.3
PIPE_RADIUS = 0.2
PIPE_RISE = 0.07
CHAIN_LENGTH = 1.0
LINK = 0.25
LINK_BAR = 0.022


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=2):
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def mooring_bitts(at):
    owner = part("mooring_bitts", at)
    iron = [slab(-0.42, 0.42, -0.15, 0.15, 0.0, 0.035, 0.012)]
    for x in (-0.25, 0.25):
        iron.append(move(lathe([(0.0, 0.035), (0.13, 0.035), (0.11, 0.06), (0.1, 0.2), (0.12, 0.24), (0.14, 0.265),
                                (0.14, 0.285), (0.12, BITTS_TALL), (0.0, BITTS_TALL)], 28), (x, 0.0, 0.0)))
    for x in (-0.38, 0.0, 0.38):
        for y in (-0.11, 0.11):
            iron.append(move(hexagon(0.03, 0.015, "Z", 0.035), (x, y, 0.0)))
    mesh(owner, "Iron", join(*iron), 40.0)
    return owner


def rope_coil(at):
    owner = part("rope_coil", at)
    rope = 0.022
    lines = []
    # Turns flaked one in another, each a little higher where it crosses the last.
    turns = 5
    points = []
    steps = 36
    for k in range(turns * steps + 1):
        t = k / steps
        radius = 0.27 - 0.035 * t
        angle = 2.0 * math.pi * t
        z = rope + 0.012 * math.sin(angle * 2.0) * 0.5 + 0.004 * t
        points.append((radius * math.cos(angle), radius * math.sin(angle) * 1.05, z))
    lines.append(tube(points, rope, 8))
    # A second tier of turns over the first, and its end led away along the deck.
    upper = []
    for k in range(3 * steps + 1):
        t = k / steps
        radius = 0.25 - 0.03 * t
        angle = -2.0 * math.pi * t
        upper.append((radius * math.cos(angle), radius * math.sin(angle) * 1.05, rope * 3.0 + 0.006 * math.sin(angle * 3.0)))
    lines.append(tube(upper, rope, 8))
    start = Vector(upper[0])
    lead = [start, Vector((0.33, -0.03, rope * 2.0)), Vector((0.42, -0.05, rope)), Vector((0.5, -0.06, rope))]
    lines.append(tube(lead, rope, 8))
    mesh(owner, "Canvas", join(*lines), 50.0)
    return owner


def deck_pipe(at):
    owner = part("deck_pipe", at)
    r = PIPE_RADIUS
    iron = [lathe([(r * 0.62, 0.0), (r, 0.0), (r, 0.015), (r * 0.82, 0.03), (r * 0.7, 0.05), (r * 0.7, PIPE_RISE),
                   (r * 0.62, PIPE_RISE), (r * 0.6, 0.02)], 32)]
    iron += [move(hexagon(0.03, 0.014, "Z", 0.015), (r * 0.86 * math.cos(a), r * 0.86 * math.sin(a), 0.0))
             for a in (2.0 * math.pi * k / 8 + math.pi / 8 for k in range(8))]
    iron.append(move(tube([(0.0, -0.018, 0.0), (0.0, -0.025, 0.02), (0.0, 0.0, 0.03), (0.0, 0.025, 0.02), (0.0, 0.018, 0.0)], 0.008, 6), (r * 0.9, 0.0, 0.03)))
    bore = cylinder(r * 0.62, 0.02, 32, "Z", 0.0, 0.0)
    move(bore, (0.0, 0.0, 0.0))
    mesh(owner, "Iron", join(*iron), 40.0)
    mesh(owner, "Bore", bore, 40.0)
    return owner


def link(centre, along_x, on_edge):
    """One studded link: an oval of round bar about a centre, its stud across it."""
    half_l = LINK * 0.8
    half_w = LINK * 0.34
    points = []
    for k in range(20):
        a = 2.0 * math.pi * k / 20
        x = (half_l - half_w) * (1.0 if math.cos(a) >= 0 else -1.0) + half_w * math.cos(a)
        w = half_w * math.sin(a)
        points.append((x, 0.0, w) if on_edge else (x, w, 0.0))
    bm = tube(points, LINK_BAR, 6, closed=True)
    stud = tube([(0.0, 0.0, -half_w + LINK_BAR) if on_edge else (0.0, -half_w + LINK_BAR, 0.0),
                 (0.0, 0.0, half_w - LINK_BAR) if on_edge else (0.0, half_w - LINK_BAR, 0.0)], LINK_BAR * 0.7, 6)
    whole = join(bm, stud)
    return move(whole, centre)


def chain_cable(at):
    owner = part("chain_cable", at)
    links = []
    count = int(round(CHAIN_LENGTH / LINK))
    half_w = LINK * 0.34
    for k in range(count):
        # A link on edge stands on the deck; the flat links lie over its ends, through it.
        on_edge = k % 2 == 1
        z = (half_w + LINK_BAR) if on_edge else LINK_BAR * 2.2
        links.append(link((LINK * (k + 0.5), 0.0, z), True, on_edge))
    mesh(owner, "Iron", join(*links), 40.0)
    return owner


clear()
stage()
mooring_bitts((0.0, 0.0, 0.0))
rope_coil((0.0, 0.8, 0.0))
deck_pipe((1.5, 0.0, 0.0))
cable = chain_cable((1.5 + PIPE_RADIUS * 0.6, 0.0, 0.0))
preview(cable, Matrix.Translation((2.5 + PIPE_RADIUS * 0.6, 0.0, 0.0)))
print(triangles())
