"""Her companionway stairs, built in the live Blender: exec this file there (it reads kit.py beside it).

A stair is put together by the game for each ramp of her data (Assets/Game/StairFittings.cs)
from these parts, to the ramp's own rise, run and width:

  stair_tread        a wooden tread a metre wide: a plank with a rounded nosing and a brass
                     strip let into it. Pivot: the end of its front top edge; it runs back
                     toward +Y, DEPTH deep behind a NOSING, and is drawn out to the stair's width.
  stair_plate_tread  the same in chequer plate, its front turned down: an engine room's.
  stair_riser        a metre square of the board that closes a step. Pivot: its lower corner.
  stair_stringer     a metre of the channel a stair's side is, lying level: the game leans
                     it to the stair's pitch by shearing it, so its ends stay plumb. Pivot:
                     on the pitch line, at the stair's edge; the stair is toward -Y.
  stair_stanchion    a handrail's stanchion, bolted to the stringer: a ball where each rail
                     passes, MID and TOP over the pitch line. Pivot as the stringer's.
  stair_rail         a metre of handrail. Pivot: the middle of its end.
"""

import math
import os

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

DEPTH, NOSING, THICK = 0.25, 0.03, 0.04
WEB, UNDER, OVER = 0.055, 0.20, 0.05
POST = 0.028
MID, TOP = 0.45, 0.90


def stair_tread(at):
    owner = part("stair_tread", at)
    section = [(0.0, DEPTH), (0.0, -0.01)]
    for step in range(1, 8):
        angle = math.radians(90 + 180 * step / 8)
        section.append((-(-0.02 + 0.02 * math.sin(angle)), -0.01 + 0.02 * math.cos(angle)))
    section += [(THICK, -0.01), (THICK, DEPTH)]
    mesh(owner, "Tread", move(prism(section, 1.0, "X"), (0.5, 0.0, 0.0)), 50.0)
    mesh(owner, "Brass", box((1.0, 0.032, 0.006), (0.5, 0.036, -0.0005), 0.0012))
    return owner


def stair_plate_tread(at):
    owner = part("stair_plate_tread", at)
    plate = join(box((1.0, DEPTH + 0.012, 0.006), (0.5, DEPTH / 2 - 0.006, -0.003)),
                 box((1.0, 0.006, 0.03), (0.5, DEPTH - 0.003, -0.015)))
    mesh(owner, "Plate", plate)
    nose = join(box((1.0, 0.007, 0.046), (0.5, -0.0115, -0.023), 0.002),
                move(cylinder(0.008, 1.0, 8, "X"), (0.0, -0.011, -0.001)))
    mesh(owner, "Iron", nose)
    return owner


def stair_riser(at):
    owner = part("stair_riser", at)
    mesh(owner, "Tread", box((1.0, 0.018, 1.0), (0.5, 0.009, 0.5)))
    return owner


def stair_stringer(at):
    owner = part("stair_stringer", at)
    web = box((1.0, 0.01, UNDER + OVER), (0.5, -WEB, (OVER - UNDER) / 2))
    flanges = [box((1.0, WEB - 0.005, 0.01), (0.5, -(WEB - 0.005) / 2, height)) for height in (OVER - 0.005, -UNDER + 0.005)]
    mesh(owner, "White", join(web, *flanges))
    return owner


def stair_stanchion(at):
    owner = part("stair_stanchion", at)
    bits = [move(cylinder(0.015, TOP + 0.13, 6, "Z", 0.0, -0.13), (0.0, -POST, 0.0))]
    ball = [(0.0, -0.030), (0.022, -0.020), (0.029, 0.0), (0.022, 0.020), (0.0, 0.030)]
    for height in (MID, TOP):
        bits.append(move(lathe(ball, 8), (0.0, -POST, height)))
    bits.append(box((0.06, WEB - POST - 0.004, 0.14), (0.0, -(WEB + POST) / 2 + 0.003, -0.07), 0.003))
    for height in (-0.03, -0.11):
        bits.append(rivet((0.0, -WEB - 0.005, height), 0.008))
    bits.append(move(lathe([(0.021, 0.0), (0.021, 0.008), (0.016, 0.012)], 8), (0.0, -POST, OVER)))
    mesh(owner, "White", join(*bits))
    return owner


def stair_rail(at):
    owner = part("stair_rail", at)
    mesh(owner, "White", tube([(0.0, 0.0, 0.0), (1.0, 0.0, 0.0)], 0.019, 10, caps=True))
    return owner


def assembled(at, rise=2.6, run=3.2, wide=1.1, plate=False):
    """A stair put together as the game does it, to look at."""
    here = Matrix.Translation(at)
    steps = max(math.ceil(rise / 0.2), round(run / 0.28))
    going = run / steps
    inner = wide - 2 * (WEB + 0.005)
    for step in range(steps):
        height = rise * (step + 0.5) / steps
        place = here @ Matrix.Translation((WEB + 0.005, going * step, height)) @ Matrix.Diagonal((inner, (going + 0.025) / (DEPTH + NOSING), 1, 1))
        preview(PARTS["stair_plate_tread" if plate else "stair_tread"], place)
        if not plate and step > 0:
            preview(PARTS["stair_riser"], here @ Matrix.Translation((WEB + 0.005, going * step + 0.012, height - rise / steps))
                    @ Matrix.Diagonal((inner, 1, rise / steps - THICK, 1)))
    for side, x in ((1.0, 0.0), (-1.0, wide)):
        # The stringer's X laid along the pitch by a shear: across stays across, plumb stays plumb.
        frame = Matrix.Identity(4)
        frame[0][0], frame[1][0], frame[2][0] = 0.0, run, rise
        frame[0][1], frame[1][1] = -side, 0.0
        preview(PARTS["stair_stringer"], here @ Matrix.Translation((x, 0, 0)) @ frame, sheared=True)
        posts = max(2, math.ceil((run - 0.24) / 1.1) + 1)
        upright = Matrix.Identity(4)
        upright[0][0], upright[1][0] = 0.0, 1.0
        upright[0][1], upright[1][1] = -side, 0.0
        for post in range(posts):
            along = 0.12 + (run - 0.24) * post / (posts - 1)
            preview(PARTS["stair_stanchion"], here @ Matrix.Translation((x, along, rise * along / run)) @ upright)
        pitch = math.atan2(rise, run)
        length = math.hypot(run - 0.24, rise * (run - 0.24) / run)
        for height, girth in ((TOP, 1.0), (MID, 0.7)):
            start = Matrix.Translation((x + side * POST, 0.12, rise * 0.12 / run + height))
            preview(PARTS["stair_rail"], here @ start @ Matrix.Rotation(math.pi / 2, 4, "Z") @ Matrix.Rotation(-pitch, 4, "Y")
                    @ Matrix.Diagonal((length, girth, girth, 1)))


clear()
stage()
PARTS = {}
for index, make in enumerate((stair_tread, stair_plate_tread, stair_riser, stair_stringer, stair_stanchion, stair_rail)):
    made = make((index * 1.4, 5.0, 0.0))
    PARTS[made.name] = made
assembled((0.0, 0.0, 0.0))
assembled((2.5, 0.0, 0.0), 1.8, 2.35, 1.1, True)
ground = bmesh.new()
bmesh.ops.create_grid(ground, size=5.0)
floor = bpy.data.meshes.new("preview floor")
ground.to_mesh(floor)
bpy.context.scene.collection.objects.link(bpy.data.objects.new("preview floor", floor))
print(triangles())
