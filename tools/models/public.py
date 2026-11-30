"""The fittings of a liner's public rooms, built in the live Blender: exec this file there (it reads kit.py beside it).

Each part stands flat on a wall of a dining saloon, a public room or a landing of her grand
staircase, or hangs from its deckhead (Assets/Game/PublicFittings.cs says where, by the Godot
game's LinerPublic and LinerDining). A part on a wall has the wall's face as Y = 0 and
stands out of it toward -Y; one hung from a deckhead has the deckhead as Z = 0 and hangs
toward -Z. Under RoomWalls.Headroom (1.85 m) nothing stands more than FLAT out of its wall,
so a body is never held off a wall by what hangs on it. Sizes: W across X, H up Z, D out of
the wall.

  pilaster_base   a pilaster's moulded base on the floor, its pivot on the floor under its
                  middle (0.3 wide, 0.15 high, 0.1 out)
  pilaster_shaft  a metre of its fluted shaft, from its pivot up (0.24 wide, 0.08 out); drawn
                  out to its height
  capital         its capital under the deckhead, hanging from its pivot at its top: an
                  abacus over volutes and a band of leaves (0.32 wide, 0.16 high, 0.11 out)
  sconce          a brass two-light sconce, its plate's middle at the pivot, tulip shades of
                  opal glass on curled arms (0.3 wide, -0.1 to 0.15 high, 0.1 out)
  wall_mirror     a mirror in a gilt frame under a cresting, its middle at the pivot (0.88
                  wide, 1.22 high, 0.03 out)
  bookcase        a bay of a glazed library bookcase from the floor: panelled cupboards under
                  three shelves of books behind glass, a cornice over (1.0 wide, 2.35 high,
                  0.11 out); drawn out to its bay
  wall_clock      a clock: a white dial in a brass bezel, its hands at ten past ten, its pivot
                  behind its dial's middle (0.32 across, 0.045 out)
  clock_panel     the grand staircase's carved oak panel: a clock in its middle at 1.6 m, a
                  robed figure either side, under a broken pediment; its pivot on the floor
                  under its middle (1.8 wide, 0.8 to 2.45 high, 0.1 out)
  sideboard       a mahogany sideboard flat on its wall: cupboards under drawers between
                  carved stiles, a brass gallery along its back (1.8 wide, 1.12 high, 0.115 out)
  serving_hatch   a serving hatch: two panelled shutters drawn down in an architrave over a
                  shelf on brackets, its pivot at its opening's middle (1.22 wide, 0.82 high,
                  0.1 out)
  fire_buckets    four red fire buckets on a rack over a head's height, its pivot on the wall
                  under the rack's middle, its brackets 0.12 under it (0.9 wide, 0.28 high, 0.3 out)
  notice_board    cork in an oak frame, notices pinned to it, its middle at the pivot (0.65
                  wide, 0.49 high, 0.026 out)
  hanging_basket  a wicker basket of greenery on three chains from a hook, from its pivot at
                  the deckhead down to 0.51 (0.48 across)
  chandelier      a ceiling rose and a gilt rod down to a corona round the lamp's globe at
                  CORONA under the deckhead, six tulip shades on its arms and crystal drops
                  under it (0.9 across, 0.4 deep)
  dome            the boat-deck landing's glass dome as seen from under it: a disc of leaded
                  glass on iron ribs in a white rim, a stepped coaming round it (3.5 across,
                  0.1 deep)
"""

import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

FLAT = 0.11
CORONA = 0.19


def slab(x0, x1, y0, y1, z0, z1, bevel=0.0, segments=2):
    """A box between two corners."""
    return box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), bevel, segments)


def panelled(x0, x1, z0, z1, back, face, margin=0.06, raised=0.008):
    """A panelled front: stiles and rails from depth back out to face, a raised panel in them."""
    return [
        slab(x0, x0 + margin, face, back, z0, z1, 0.003, 1),
        slab(x1 - margin, x1, face, back, z0, z1, 0.003, 1),
        slab(x0 + margin, x1 - margin, face, back, z0, z0 + margin, 0.003, 1),
        slab(x0 + margin, x1 - margin, face, back, z1 - margin, z1, 0.003, 1),
        slab(x0 + margin, x1 - margin, face + raised, back, z0 + margin, z1 - margin, 0.008, 2),
    ]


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


def knob(x, z, y0, out, radius=0.012):
    bm = lathe([(0.0, 0.0), (radius * 0.5, 0.0), (radius * 0.5, out * 0.5), (radius, out * 0.75), (radius * 0.85, out), (0.0, out)], 10, "-Y")
    return move(bm, (x, y0, z))


def tulip(at, down=False):
    """A tulip shade of opal glass, its mouth up (or down), its foot at a point."""
    profile = [(0.0, 0.0), (0.014, 0.0), (0.03, 0.03), (0.042, 0.07), (0.05, 0.1), (0.046, 0.104), (0.036, 0.074), (0.024, 0.036), (0.0, 0.03)]
    bm = lathe(profile, 16, "-Z" if down else "Z")
    return move(bm, at)


def pilaster_base(at):
    owner = part("pilaster_base", at)
    # A plinth, a torus, a scotia and a fillet up to the shaft.
    profile = [(0.0, 0.0), (-0.1, 0.0), (-0.1, 0.06), (-0.092, 0.064), (-0.085, 0.075), (-0.086, 0.088), (-0.092, 0.095),
               (-0.09, 0.104), (-0.078, 0.11), (-0.074, 0.13), (-0.08, 0.135), (-0.08, 0.15), (0.0, 0.15)]
    white = [side_profile(profile, -0.15, 0.15)]
    mesh(owner, "White", join(*white), 35.0)
    return owner


def pilaster_shaft(at):
    owner = part("pilaster_shaft", at)
    white = [slab(-0.12, 0.12, -0.06, 0.0, 0.0, 1.0)]
    # Five flutes: fillets between them standing proud of the shaft's face.
    for k in range(6):
        x = -0.1 + k * 0.04
        white.append(slab(x - 0.008, x + 0.008, -0.08, -0.06, 0.0, 1.0, 0.003, 1))
    white += [slab(-0.12, -0.108, -0.08, -0.06, 0.0, 1.0), slab(0.108, 0.12, -0.08, -0.06, 0.0, 1.0)]
    mesh(owner, "White", join(*white), 35.0)
    return owner


def capital(at):
    owner = part("capital", at)
    white = [slab(-0.16, 0.16, -0.11, 0.0, -0.035, 0.0, 0.004, 1)]  # the abacus
    white.append(slab(-0.13, 0.13, -0.085, 0.0, -0.16, -0.035, 0.004, 1))  # the bell
    white.append(slab(-0.125, 0.125, -0.09, 0.0, -0.16, -0.145, 0.003, 1))  # the necking
    for side in (-1, 1):
        # A volute curling under each corner of the abacus.
        points = []
        for step in range(19):
            angle = math.radians(90 - step * 30)
            radius = 0.032 * (1.0 - step / 24)
            points.append((side * (0.12 + radius * math.cos(angle) * side), -0.09, -0.07 + radius * math.sin(angle)))
        white.append(tube(points, 0.009, 8))
    for k in range(5):
        x = -0.1 + k * 0.05
        leaf = prism([(-0.02, -0.145), (0.02, -0.145), (0.016, -0.09), (0.0, -0.06), (-0.016, -0.09)], 0.012, "-Y", 0.003, 1)
        move(leaf, (x, -0.092, 0.0))
        white.append(leaf)
    mesh(owner, "White", join(*white), 35.0)
    return owner


def sconce(at):
    owner = part("sconce", at)
    brass = [lathe([(0.0, 0.0), (0.045, 0.0), (0.05, 0.004), (0.046, 0.012), (0.03, 0.018), (0.012, 0.03), (0.0, 0.03)], 20, "-Y")]
    brass[0] = join(brass[0])
    bmesh.ops.scale(brass[0], vec=(1.0, 1.0, 1.9), verts=brass[0].verts)
    for side in (-1, 1):
        arm = [(0.0, -0.025, -0.02), (side * 0.04, -0.06, -0.05), (side * 0.09, -0.075, -0.03), (side * 0.11, -0.072, 0.0),
               (side * 0.11, -0.07, 0.02)]
        brass.append(tube(arm, 0.007, 8))
        cup = lathe([(0.0, 0.0), (0.02, 0.0), (0.022, 0.012), (0.016, 0.02), (0.0, 0.02)], 12, "Z")
        brass.append(move(cup, (side * 0.11, -0.07, 0.02)))
    brass.append(move(lathe([(0.0, 0.0), (0.012, 0.004), (0.006, 0.03), (0.0, 0.035)], 10, "-Z"), (0.0, -0.022, -0.05)))
    opal = [tulip((side * 0.11, -0.07, 0.035)) for side in (-1, 1)]
    mesh(owner, "Brass", join(*brass), 40.0)
    mesh(owner, "Opal", join(*opal), 60.0)
    return owner


def wall_mirror(at):
    owner = part("wall_mirror", at)
    w, h = 0.44, 0.61
    moulding = [(0.0, 0.0), (-0.012, 0.0), (-0.02, 0.008), (-0.026, 0.022), (-0.02, 0.038), (-0.01, 0.045), (0.0, 0.045)]
    frame = []
    # The frame's four sides, mitred: each a moulding drawn along its side.
    for z0, z1, x0, x1 in ((-h - 0.045, -h, -w - 0.045, w + 0.045), (h, h + 0.045, -w - 0.045, w + 0.045)):
        frame.append(slab(x0, x1, -0.026, 0.0, z0, z1, 0.008, 2))
    for x0, x1 in ((-w - 0.045, -w), (w, w + 0.045)):
        frame.append(slab(x0, x1, -0.026, 0.0, -h, h, 0.008, 2))
    # A cresting over it: a shell between scrolls.
    crest = prism([(-0.2, 0.0), (0.2, 0.0), (0.16, 0.04), (0.08, 0.06), (0.0, 0.1), (-0.08, 0.06), (-0.16, 0.04)], 0.02, "-Y", 0.004, 1)
    move(crest, (0.0, -0.012, h + 0.045))
    frame.append(crest)
    back = slab(-w, w, -0.008, 0.0, -h, h)
    glass = slab(-w, w, -0.012, -0.008, -h, h)
    mesh(owner, "Brass", join(*frame), 35.0)
    mesh(owner, "Dark", back, 35.0)
    mesh(owner, "Mirror", glass, 35.0)
    return owner


BOOK_FINISHES = ("Upholstery", "Serge", "Baize", "Leather", "Canvas")


def bookcase(at):
    owner = part("bookcase", at)
    wood = [slab(-0.5, 0.5, -0.02, 0.0, 0.0, 2.3)]  # the back
    wood.append(slab(-0.5, 0.5, -0.11, 0.0, 0.0, 0.1, 0.003, 1))  # the plinth
    wood += panelled(-0.48, -0.005, 0.1, 0.86, -0.1, -0.11, 0.045)
    wood += panelled(0.005, 0.48, 0.1, 0.86, -0.1, -0.11, 0.045)
    wood.append(slab(-0.5, 0.5, -0.1, -0.02, 0.1, 0.86))
    wood.append(slab(-0.5, 0.5, -0.11, 0.0, 0.86, 0.9, 0.004, 1))  # the cupboards' top
    for x in (-0.5, 0.5):
        wood.append(slab(x - 0.02 if x > 0 else x, x if x > 0 else x + 0.02, -0.11, 0.0, 0.9, 2.25, 0.003, 1))
    shelves = [0.9, 1.36, 1.82]
    for z in shelves[1:]:
        wood.append(slab(-0.48, 0.48, -0.1, 0.0, z - 0.02, z))
    wood.append(slab(-0.5, 0.5, -0.11, 0.0, 2.25, 2.3, 0.004, 1))
    wood.append(side_profile([(0.0, 2.3), (-0.11, 2.3), (-0.11, 2.32), (-0.125, 2.33), (-0.125, 2.35), (0.0, 2.35)], -0.51, 0.51))
    # The glazed doors' bars before the shelves.
    brass = [knob(0.0, 0.5, -0.11, 0.02, 0.01), knob(-0.03, 0.5, -0.11, 0.02, 0.01)]
    frame = [slab(-0.48, 0.48, -0.105, -0.095, 2.21, 2.25), slab(-0.005, 0.005, -0.105, -0.095, 0.9, 2.25)]
    glass = [slab(-0.48, 0.48, -0.1, -0.098, 0.9, 2.21)]
    books = {name: [] for name in BOOK_FINISHES}
    spine = 0
    for low, high in zip(shelves, shelves[1:] + [2.25]):
        x = -0.47
        while x < 0.46:
            wide = min(0.03 + 0.012 * ((spine * 7) % 4), 0.47 - x)
            if wide < 0.015:
                break
            tall = (high - low - 0.04) * (0.7 + 0.07 * ((spine * 5) % 4))
            deep = 0.06 + 0.01 * (spine % 3)
            lean = 0.0
            books[BOOK_FINISHES[(spine * 3) % len(BOOK_FINISHES)]].append(slab(x + 0.002, x + wide - 0.002, -0.02 - deep, -0.02, low, low + tall, 0.003, 1))
            x += wide + lean
            spine += 1
            if spine % 11 == 0:
                x += 0.04
    mesh(owner, "Wood", join(*wood, *frame), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    mesh(owner, "Glass", join(*glass), 35.0)
    for name, pieces in books.items():
        if pieces:
            mesh(owner, name, join(*pieces), 35.0)
    return owner


def clock_face(owner_name, centre, radius=0.16, finish_suffix=None):
    """A clock's pieces about a centre on a face toward -Y: its bezel, dial and hands."""
    cx, cy, cz = centre
    bezel = lathe([(0.0, 0.0), (radius, 0.0), (radius, 0.025), (radius - 0.012, 0.045), (radius - 0.024, 0.04), (radius - 0.026, 0.03), (0.0, 0.03)], 32, "-Y")
    move(bezel, (cx, cy, cz))
    dial = move(cylinder(radius - 0.025, 0.002, 32, "-Y", 0.0, 0.031), (cx, cy, cz))
    hands = []
    for angle, length, width in ((math.radians(60), 0.07, 0.008), (math.radians(-30 + 90 - 150), 0.1, 0.005)):
        pass
    # Ten past ten: the hour hand toward ten, the minute hand toward two.
    for angle, length, width in ((math.radians(150), radius * 0.48, 0.009), (math.radians(30), radius * 0.72, 0.005)):
        tip = (cx + length * math.cos(angle), cy - 0.035, cz + length * math.sin(angle))
        hands.append(tube([(cx, cy - 0.035, cz), tip], width * 0.5, 4))
    for k in range(12):
        angle = math.radians(k * 30)
        r0, r1 = radius - 0.045, radius - 0.032
        hands.append(slab(-0.003, 0.003, -0.0345, -0.033, r0, r1))
        bmesh.ops.rotate(hands[-1], verts=hands[-1].verts, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(angle, 3, "Y"))
        move(hands[-1], (cx, cy, cz))
    hands.append(move(cylinder(0.007, 0.006, 10, "-Y", 0.0, 0.033), (cx, cy, cz)))
    return bezel, dial, hands


def wall_clock(at):
    owner = part("wall_clock", at)
    bezel, dial, hands = clock_face("wall_clock", (0.0, 0.0, 0.0))
    mesh(owner, "Brass", bezel, 35.0)
    mesh(owner, "White", dial, 35.0)
    mesh(owner, "Iron", join(*hands), 35.0)
    return owner


def figure(x, side):
    """A robed figure carved in low relief, standing out of the panel toward -Y."""
    pieces = []
    robe = prism([(-0.11, 1.02), (0.11, 1.02), (0.09, 1.5), (0.1, 1.78), (0.06, 1.86), (-0.06, 1.86), (-0.1, 1.78), (-0.09, 1.5)], 0.03, "-Y", 0.008, 2)
    move(robe, (x, -0.035, 0.0))
    pieces.append(robe)
    # Its folds, a reaching arm toward the clock, a head and a wing behind.
    for k in range(3):
        fx = x + (k - 1) * 0.05
        pieces.append(tube([(fx, -0.05, 1.04), (fx + 0.01 * (k - 1), -0.052, 1.45)], 0.011, 6))
    pieces.append(tube([(x - side * 0.04, -0.05, 1.76), (x - side * 0.17, -0.055, 1.7), (x - side * 0.26, -0.055, 1.66)], 0.022, 8))
    head = move(lathe([(0.0, 0.0), (0.035, 0.01), (0.05, 0.05), (0.045, 0.09), (0.0, 0.11)], 12, "Z"), (x, -0.05, 1.87))
    bmesh.ops.scale(head, vec=(1.0, 0.6, 1.0), verts=head.verts, space=Matrix.Translation((-x, 0.05, -1.87)))
    pieces.append(head)
    wing = prism([(0.0, 1.5), (side * 0.16, 1.62), (side * 0.2, 1.84), (side * 0.12, 1.96), (side * 0.04, 1.9)], 0.015, "-Y", 0.005, 1)
    move(wing, (x, -0.025, 0.0))
    pieces.append(wing)
    return pieces


def clock_panel(at):
    owner = part("clock_panel", at)
    carved = [slab(-0.8, 0.8, -0.018, 0.0, 0.85, 2.35, 0.006, 2)]
    carved += [slab(-0.8, -0.72, -0.03, 0.0, 0.85, 2.35, 0.006, 2), slab(0.72, 0.8, -0.03, 0.0, 0.85, 2.35, 0.006, 2),
               slab(-0.8, 0.8, -0.03, 0.0, 0.85, 0.92, 0.006, 2)]
    for side in (-1, 1):
        carved += figure(side * 0.45, side)
    # The broken pediment over it on its entablature, the clock's arch between.
    carved.append(slab(-0.9, 0.9, -0.1, 0.0, 2.3, 2.38, 0.008, 2))
    carved.append(side_profile([(0.0, 2.38), (-0.1, 2.38), (-0.1, 2.4), (-0.11, 2.42), (0.0, 2.42)], -0.9, 0.9))
    for side in (-1, 1):
        rake = prism([(side * 0.3, 2.42), (side * 0.9, 2.42), (side * 0.9, 2.45), (side * 0.3, 2.55)], 0.08, "-Y", 0.006, 1)
        move(rake, (0.0, -0.04, 0.0))
        carved.append(rake)
    carved.append(move(lathe([(0.0, 0.0), (0.05, 0.0), (0.035, 0.05), (0.045, 0.09), (0.0, 0.13)], 12, "Z"), (0.0, -0.05, 2.42)))
    # The clock's surround: a wreath of leaves round the bezel.
    for k in range(16):
        angle = 2 * math.pi * k / 16
        leaf = prism([(-0.02, 0.0), (0.0, -0.012), (0.03, 0.0), (0.0, 0.012)], 0.012, "-Y", 0.003, 1)
        bmesh.ops.rotate(leaf, verts=leaf.verts, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(-angle, 3, "Y"))
        move(leaf, (0.2 * math.cos(angle), -0.025, 1.6 + 0.2 * math.sin(angle)))
        carved.append(leaf)
    bezel, dial, hands = clock_face("clock_panel", (0.0, -0.018, 1.6))
    mesh(owner, "Wood", join(*carved), 35.0)
    mesh(owner, "Brass", bezel, 35.0)
    mesh(owner, "White", dial, 35.0)
    mesh(owner, "Iron", join(*hands), 35.0)
    return owner


def sideboard(at):
    owner = part("sideboard", at)
    wood = [slab(-0.88, 0.88, -0.1, 0.0, 0.0, 0.08, 0.004, 1)]
    wood.append(slab(-0.88, 0.88, -0.09, 0.0, 0.08, 0.95))
    for k in range(3):
        x0 = -0.84 + k * 0.56
        x1 = x0 + 0.54
        wood += panelled(x0, x1, 0.12, 0.66, -0.09, -0.102, 0.045)
        wood += panelled(x0, x1, 0.7, 0.9, -0.09, -0.1, 0.035, 0.005)
    for x in (-0.88, -0.3, 0.26, 0.84):
        wood.append(slab(x, x + 0.04, -0.108, 0.0, 0.08, 0.95, 0.006, 2))
    wood.append(slab(-0.9, 0.9, -0.115, 0.0, 0.95, 0.99, 0.008, 2))
    brass = []
    for k in range(3):
        x = -0.57 + k * 0.56
        brass.append(knob(x, 0.8, -0.1, 0.02, 0.009))
        brass.append(slab(x - 0.006, x + 0.006, -0.104, -0.1, 0.5, 0.56, 0.002, 1))
    brass.append(tube([(-0.86, -0.02, 1.12), (0.86, -0.02, 1.12)], 0.006, 8))
    for k in range(9):
        x = -0.86 + k * 0.215
        brass.append(tube([(x, -0.02, 0.99), (x, -0.02, 1.12)], 0.004, 6))
    for side in (-1, 1):
        brass.append(move(lathe([(0.0, 0.0), (0.012, 0.0), (0.012, 0.01), (0.008, 0.02), (0.0, 0.03)], 10, "Z"), (side * 0.86, -0.02, 1.12)))
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    return owner


def serving_hatch(at):
    owner = part("serving_hatch", at)
    w, h = 0.55, 0.35
    white = [slab(-w - 0.06, -w, -0.03, 0.0, -h - 0.02, h + 0.06, 0.004, 1), slab(w, w + 0.06, -0.03, 0.0, -h - 0.02, h + 0.06, 0.004, 1),
             slab(-w - 0.06, w + 0.06, -0.03, 0.0, h, h + 0.06, 0.004, 1)]
    white.append(side_profile([(0.0, h + 0.06), (-0.05, h + 0.06), (-0.06, h + 0.08), (-0.06, h + 0.1), (0.0, h + 0.1)], -w - 0.09, w + 0.09))
    wood = [slab(-w, w, -0.02, 0.0, -h, h)]
    for x0, x1 in ((-w, -0.005), (0.005, w)):
        wood += panelled(x0, x1, -h, h, -0.02, -0.032, 0.04)
    wood.append(slab(-w - 0.1, w + 0.1, -0.1, 0.0, -h - 0.05, -h - 0.02, 0.004, 1))
    for x in (-w + 0.05, w - 0.05):
        wood.append(side_profile([(0.0, -h - 0.05), (-0.09, -h - 0.05), (0.0, -h - 0.15)], x - 0.01, x + 0.01))
    brass = [knob(x, -h + 0.06, -0.032, 0.02, 0.008) for x in (-0.06, 0.06)]
    mesh(owner, "White", join(*white), 35.0)
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    return owner


def fire_buckets(at):
    owner = part("fire_buckets", at)
    iron = [slab(-0.45, 0.45, -0.3, 0.0, 0.0, 0.025, 0.003, 1)]
    for x in (-0.4, 0.4):
        iron.append(side_profile([(0.0, -0.12), (0.0, 0.0), (-0.28, 0.0), (-0.28, 0.02), (-0.02, 0.02), (-0.02, -0.12)], x - 0.008, x + 0.008))
    iron.append(tube([(-0.45, -0.29, 0.14), (0.45, -0.29, 0.14)], 0.006, 6))
    signal = []
    white = []
    for k in range(4):
        x = -0.33 + k * 0.22
        bucket = lathe([(0.0, 0.0), (0.075, 0.0), (0.1, 0.22), (0.104, 0.225), (0.094, 0.225), (0.07, 0.006), (0.0, 0.006)], 20, "Z")
        move(bucket, (x, -0.15, 0.025))
        signal.append(bucket)
        handle = tube(arc((x, -0.15, 0.25), 0.1, 0, 180, 8, "XZ"), 0.003, 4)
        iron.append(handle)
        band = lathe([(0.088, 0.15), (0.094, 0.15), (0.096, 0.19), (0.09, 0.19)], 20, "Z")
        move(band, (x, -0.15, 0.025))
        white.append(band)
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Signal", join(*signal), 40.0)
    mesh(owner, "White", join(*white), 40.0)
    return owner


def notice_board(at):
    owner = part("notice_board", at)
    w, h = 0.325, 0.245
    wood = [slab(-w, w, -0.026, 0.0, h - 0.04, h, 0.004, 1), slab(-w, w, -0.026, 0.0, -h, -h + 0.04, 0.004, 1),
            slab(-w, -w + 0.04, -0.026, 0.0, -h + 0.04, h - 0.04, 0.004, 1), slab(w - 0.04, w, -0.026, 0.0, -h + 0.04, h - 0.04, 0.004, 1)]
    cork = slab(-w + 0.04, w - 0.04, -0.012, 0.0, -h + 0.04, h - 0.04)
    papers = []
    brass = []
    for x, z, half in ((-0.17, 0.08, 0.07), (0.02, 0.1, 0.08), (0.19, 0.06, 0.06), (-0.12, -0.11, 0.06), (0.13, -0.1, 0.07)):
        papers.append(slab(x - half, x + half, -0.014, -0.012, z - half * 1.3, z + half * 1.3))
        brass.append(move(cylinder(0.006, 0.004, 8, "-Y", 0.0, 0.014), (x, 0.0, z + half * 1.3 - 0.015)))
    mesh(owner, "Wood", join(*wood), 35.0)
    mesh(owner, "Leather", cork, 35.0)
    mesh(owner, "Linen", join(*papers), 35.0)
    mesh(owner, "Brass", join(*brass), 35.0)
    return owner


def hanging_basket(at):
    owner = part("hanging_basket", at)
    iron = [move(lathe([(0.0, 0.0), (0.03, 0.0), (0.02, -0.02), (0.0, -0.02)], 10, "Z"), (0.0, 0.0, 0.0))]
    iron.append(tube(arc((0.0, 0.0, -0.05), 0.015, 0, 360, 8, "XZ")[:-1], 0.003, 4, closed=True))
    for k in range(3):
        angle = 2 * math.pi * k / 3
        iron.append(tube([(0.0, 0.0, -0.065), (0.17 * math.cos(angle), 0.17 * math.sin(angle), -0.35)], 0.0025, 4))
    wicker = lathe([(0.0, -0.51), (0.06, -0.505), (0.13, -0.47), (0.17, -0.42), (0.18, -0.35), (0.17, -0.35), (0.16, -0.41), (0.12, -0.46), (0.0, -0.49)], 20, "Z")
    rim = tube(arc((0.0, 0.0, -0.35), 0.178, 0, 360, 20, "XY")[:-1], 0.008, 6, closed=True)
    leaves = []
    for k in range(14):
        angle = 2 * math.pi * k / 14 + 0.3 * (k % 2)
        reach = 0.2 + 0.04 * (k % 3)
        droop = -0.33 - 0.12 * (k % 4)
        leaf = prism([(0.0, -0.02), (reach * 0.5, -0.04), (reach, 0.0), (reach * 0.5, 0.035)], 0.01, "Z", 0.002, 1)
        bmesh.ops.rotate(leaf, verts=leaf.verts, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(math.radians(-25 - 10 * (k % 3)), 3, "Y"))
        bmesh.ops.rotate(leaf, verts=leaf.verts, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(angle, 3, "Z"))
        move(leaf, (0.1 * math.cos(angle), 0.1 * math.sin(angle), droop + 0.03))
        leaves.append(leaf)
    leaves.append(move(lathe([(0.0, -0.35), (0.16, -0.35), (0.12, -0.28), (0.05, -0.25), (0.0, -0.24)], 14, "Z"), (0.0, 0.0, 0.0)))
    mesh(owner, "Iron", join(*iron), 35.0)
    mesh(owner, "Tread", join(wicker, rim), 40.0)
    mesh(owner, "Baize", join(*leaves), 60.0)
    return owner


def chandelier(at):
    owner = part("chandelier", at)
    brass = [lathe([(0.0, 0.0), (0.16, 0.0), (0.155, -0.01), (0.12, -0.02), (0.08, -0.035), (0.03, -0.04), (0.0, -0.04)], 32, "Z")]
    # Leaves round the rose.
    for k in range(12):
        angle = 2 * math.pi * k / 12
        leaf = prism([(0.03, -0.01), (0.09, -0.025), (0.15, -0.005), (0.09, 0.01)], 0.008, "Z", 0.002, 1)
        bmesh.ops.rotate(leaf, verts=leaf.verts, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(angle, 3, "Z"))
        move(leaf, (0.0, 0.0, -0.012))
        brass.append(leaf)
    # Three rods down from it to the corona round the globe.
    for k in range(3):
        angle = 2 * math.pi * k / 3 + math.pi / 6
        brass.append(tube([(0.06 * math.cos(angle), 0.06 * math.sin(angle), -0.04), (0.38 * math.cos(angle), 0.38 * math.sin(angle), -CORONA)], 0.006, 6))
    brass.append(tube(arc((0.0, 0.0, -CORONA), 0.42, 0, 360, 36, "XY")[:-1], 0.012, 8, closed=True))
    brass.append(tube(arc((0.0, 0.0, -CORONA - 0.03), 0.4, 0, 360, 36, "XY")[:-1], 0.007, 6, closed=True))
    opal = []
    glass = []
    for k in range(6):
        angle = 2 * math.pi * k / 6
        c, s = math.cos(angle), math.sin(angle)
        brass.append(tube([(0.4 * c, 0.4 * s, -CORONA), (0.47 * c, 0.47 * s, -CORONA - 0.03), (0.5 * c, 0.5 * s, -CORONA - 0.01)], 0.006, 6))
        cup = lathe([(0.0, 0.0), (0.018, 0.0), (0.02, 0.012), (0.0, 0.014)], 10, "Z")
        brass.append(move(cup, (0.5 * c, 0.5 * s, -CORONA - 0.01)))
        opal.append(tulip((0.5 * c, 0.5 * s, -CORONA + 0.004)))
    # Crystal drops hung round the corona, and a pendant drop under its middle by its rods.
    for k in range(24):
        angle = 2 * math.pi * (k + 0.5) / 24
        c, s = math.cos(angle), math.sin(angle)
        length = 0.06 + 0.03 * (k % 2)
        drop = lathe([(0.0, 0.0), (0.008, -0.01), (0.012, -length * 0.6), (0.0, -length)], 6, "Z")
        glass.append(move(drop, (0.41 * c, 0.41 * s, -CORONA - 0.035)))
        brass.append(tube([(0.41 * c, 0.41 * s, -CORONA - 0.03), (0.41 * c, 0.41 * s, -CORONA - 0.036)], 0.002, 4))
    for k in range(3):
        angle = 2 * math.pi * k / 3 + math.pi / 6
        c, s = math.cos(angle), math.sin(angle)
        glass.append(move(lathe([(0.0, 0.0), (0.012, -0.02), (0.016, -0.08), (0.0, -0.13)], 6, "Z"), (0.38 * c, 0.38 * s, -CORONA - 0.04)))
    finial = lathe([(0.0, 0.0), (0.02, -0.02), (0.03, -0.06), (0.015, -0.1), (0.008, -0.14), (0.0, -0.17)], 12, "Z")
    brass.append(move(finial, (0.0, 0.0, -0.27)))
    mesh(owner, "Brass", join(*brass), 40.0)
    mesh(owner, "Opal", join(*opal), 60.0)
    mesh(owner, "Glass", join(*glass), 60.0)
    return owner


def dome(at):
    owner = part("dome", at)
    radius = 1.5
    coaming = radius + 0.12
    white = []
    # The rim round the glass and the coaming stepped down round it, its inside facing in.
    white.append(lathe([(radius - 0.04, -0.02), (coaming, -0.02), (coaming, -0.1), (coaming + 0.25, -0.1), (coaming + 0.25, -0.005),
                        (coaming + 0.3, 0.0), (radius - 0.04, 0.0)], 48, "Z"))
    glass = [lathe([(0.0, -0.012), (radius, -0.012), (radius, -0.008), (0.0, -0.008)], 48, "Z")]
    iron = []
    for k in range(8):
        angle = math.pi * k / 8
        c, s = math.cos(angle), math.sin(angle)
        iron.append(tube([(-radius * c, -radius * s, -0.03), (radius * c, radius * s, -0.03)], 0.014, 6))
    for ring in (0.5, 1.0):
        iron.append(tube(arc((0.0, 0.0, -0.028), ring * radius, 0, 360, 40, "XY")[:-1], 0.01, 6, closed=True))
    iron.append(move(cylinder(0.12, 0.03, 24, "Z", 0.004, -0.05), (0.0, 0.0, 0.0)))
    mesh(owner, "White", join(*white), 35.0)
    mesh(owner, "Glass", join(*glass), 35.0)
    mesh(owner, "Iron", join(*iron), 35.0)
    return owner


clear()
stage()
backdrop = slab(-1.0, 9.0, 0.0, 0.05, 0.0, 2.6)
holder = part("preview wall", (0.0, 0.0, 0.0))
data = bpy.data.meshes.new("preview wall")
backdrop.to_mesh(data)
backdrop.free()
shown = bpy.data.objects.new("preview wall.White", data)
shown.data.materials.append(finish("White"))
bpy.context.scene.collection.objects.link(shown)
shown.parent = holder
pilaster_base((-0.5, 0.0, 0.0))
pilaster_shaft((-0.5, 0.0, 0.15))
capital((-0.5, 0.0, 2.6))
sconce((0.2, 0.0, 1.7))
wall_mirror((1.0, 0.0, 1.55))
bookcase((2.3, 0.0, 0.0))
wall_clock((3.3, 0.0, 1.8))
clock_panel((4.5, 0.0, 0.0))
sideboard((6.5, 0.0, 0.0))
serving_hatch((8.2, 0.0, 1.3))
fire_buckets((8.2, 0.0, 1.85))
notice_board((3.3, 0.0, 1.3))
hanging_basket((1.0, -1.2, 2.6))
chandelier((3.0, -1.4, 2.6))
dome((6.0, -2.5, 2.6))
print(triangles())
