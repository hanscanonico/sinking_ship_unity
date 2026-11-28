"""Her ventilators, built in the live Blender: exec this file there (it reads kit.py beside it).

cowl_vent — a cowl ventilator of 1912: a round steel trunk out of the deck on a flanged
foot, bent over at its head into a cowl that flares to a bell mouth, painted white without
and red-lead dark within. Made for a trunk RADIUS round standing TALL over the deck (the
Godot game's cowl_vent_30, 2.5 m); the game sets it down for any other trunk scaled across
to its radius and up to its height. Its pivot is on the deck at the trunk's axis; its
mouth faces -Y, the way a part stands out of a wall (the game turns it to face forward).
Nothing of it reaches further than REACH past the trunk's side, or higher than TALL.

mushroom_vent — a low mushroom-topped ventilator over a small trunk: the trunk, a cap
spread over it on a gap. Made for a trunk MUSHROOM round, MUSHROOM_TALL over the deck.
"""

import math
import os

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

RADIUS = 0.3
TALL = 2.5
REACH = 0.75
BEND = 0.42
FLARE = 1.75

MUSHROOM = 0.25
MUSHROOM_TALL = 0.8

SIDES = 28
ALONG = 14


def ring_frame(theta):
    """The bend's centre line at an angle theta from upright toward -Y, and its tangent."""
    foot = TALL - BEND - RADIUS * FLARE - 0.02
    centre = Vector((0.0, -BEND * (1.0 - math.cos(theta)), foot + BEND * math.sin(theta)))
    tangent = Vector((0.0, -math.sin(theta), math.cos(theta)))
    return centre, tangent


def cowl_skin(inset, flip):
    """The trunk and cowl as one surface: a ring up the trunk and round the bend, flaring;
    inset draws it that much smaller, for its inside."""
    bm = bmesh.new()
    foot = TALL - BEND - RADIUS * FLARE - 0.02
    rings = []
    stations = [(Vector((0.0, 0.0, z)), Vector((0.0, 0.0, 1.0)), RADIUS) for z in (0.0, foot * 0.5, foot)]
    for step in range(1, ALONG + 1):
        t = step / ALONG
        centre, tangent = ring_frame(t * math.pi * 0.5)
        stations.append((centre, tangent, RADIUS * (1.0 + (FLARE - 1.0) * t ** 2.2)))
    for centre, tangent, radius in stations:
        side = Vector((1.0, 0.0, 0.0))
        other = tangent.cross(side).normalized()
        rings.append([bm.verts.new(centre + (radius - inset) * (math.cos(a) * side + math.sin(a) * other))
                      for a in (2.0 * math.pi * k / SIDES for k in range(SIDES))])
    for low, high in zip(rings, rings[1:]):
        for k in range(SIDES):
            after = (k + 1) % SIDES
            face = (low[k], low[after], high[after], high[k])
            bm.faces.new(tuple(reversed(face)) if flip else face)
    return bm, rings


def cowl_vent(at):
    owner = part("cowl_vent", at)
    outside, outer = cowl_skin(0.0, False)
    inside, inner = cowl_skin(0.012, False)
    # The mouth's lip: a rolled edge joining outside to inside.
    centre, tangent = ring_frame(math.pi * 0.5)
    lip = tube([centre + RADIUS * FLARE * (math.cos(a) * Vector((1.0, 0.0, 0.0)) + math.sin(a) * tangent.cross(Vector((1.0, 0.0, 0.0))).normalized())
                for a in (2.0 * math.pi * k / SIDES for k in range(SIDES))], 0.014, 8, closed=True)
    # The flanged foot on the deck.
    flange = cylinder(RADIUS + 0.06, 0.025, SIDES, "Z", 0.006)
    mesh(owner, "White", join(outside, lip, flange), 50.0)
    mesh(owner, "Iron", inside, 50.0, inward=True)
    return owner


def mushroom_vent(at):
    owner = part("mushroom_vent", at)
    trunk = cylinder(MUSHROOM, MUSHROOM_TALL - 0.2, SIDES, "Z", 0.0)
    flange = cylinder(MUSHROOM + 0.05, 0.025, SIDES, "Z", 0.006)
    cap = lathe([(0.0, MUSHROOM_TALL), (MUSHROOM * 1.25, MUSHROOM_TALL - 0.03), (MUSHROOM * 1.45, MUSHROOM_TALL - 0.09),
                 (MUSHROOM * 1.45, MUSHROOM_TALL - 0.12), (MUSHROOM * 1.2, MUSHROOM_TALL - 0.12), (0.0, MUSHROOM_TALL - 0.1)], SIDES)
    stem = cylinder(MUSHROOM * 0.35, 0.14, 12, "Z", 0.0, MUSHROOM_TALL - 0.22)
    mesh(owner, "White", join(trunk, flange, cap, stem), 50.0)
    return owner


clear()
stage()
cowl_vent((0.0, 0.0, 0.0))
mushroom_vent((1.5, 0.0, 0.0))
print(triangles())
