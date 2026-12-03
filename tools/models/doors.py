"""Her doors, built in the live Blender: exec this file there (it reads kit.py beside it).

Every part is modelled for a doorway 1.1 m wide and 2.1 m high, the size nearly all of her
data's are, and the game fits it to the doorway it finds (Assets/Game/DoorFittings.cs): a
leaf is scaled a little, a frame is laid from short pieces, a sill and a lining are drawn
out. A part that stands on a wall has the wall's face as Y = 0 and stands out toward -Y.

Steel, for a doorway to the open deck or in her working spaces:
  steel_leaf          a weathertight door: a plate with pressed panels, a stiffening frame
                      inside, six dogs, a fixed light, hinge straps. Pivot: its hinge pin at
                      the sill, PIN_OUT proud of the wall and PIN_ASIDE outside the jamb.
  steel_hinge         the bracket on the frame that carries a hinge pin. Pivot: the pin.
  steel_frame_corner  the frame round an upper corner, rounded: a flat bar on the wall and
                      a lip standing at the doorway's edge. Pivot: the doorway's corner.
  steel_frame_bar     BAR of the frame's straight run, with one rivet. Pivot: the edge.
  steel_sill          a metre of threshold bar. Pivot: its end, on the wall's face.
  wt_leaf             a watertight door's sliding leaf: a plate stiffened on both faces.
                      Pivot: the foot of its leading edge, the middle of its thickness; it
                      runs back toward +X.
Wood, for a doorway between rooms people live in:
  wood_leaf           a six-panelled door with brass knobs and hinges. Pivot: its hinge pin
                      at the sill, WOOD_PIN_OUT proud of the wall, at the jamb.
  wood_frame_bar      a metre of moulded casing. Pivot: the doorway's edge on the wall.
  wood_frame_block    the turned block where two casings meet. Pivot: the doorway's corner.
  wood_lining         a metre square of the board that lines the doorway through the wall.
  wood_sill           a metre of brass threshold.
  wood_transom        a metre square of the board that fills a doorway over its door.
"""

import math
import os

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

WIDE, HIGH = 1.1, 2.1
PIN_OUT, PIN_ASIDE = 0.085, 0.045
BAR = 0.15
CORNER = 0.26
BAND, LIP, PROUD = 0.06, 0.008, 0.04
WOOD_PIN_OUT = 0.012
CASING = 0.075


def dog(x, z, angle_deg, face, inner):
    """A dog: a boss on the leaf, a lever to work it by on one face and the arm that bears on the frame on the other."""
    bits = []
    turned = Matrix.Translation((x, 0.0, z)) @ Matrix.Rotation(math.radians(angle_deg), 4, "Y")
    boss = cylinder(0.027, 0.012, 12, "-Y", 0.003, 0.0)
    move(boss, (0.0, face, 0.0))
    bits.append(boss)
    lever = prism([(-0.024, -0.019), (0.0, -0.024), (0.13, -0.012), (0.15, -0.006), (0.15, 0.006), (0.13, 0.012),
                   (0.0, 0.024), (-0.024, 0.019)], 0.015, "-Y", 0.004)
    move(lever, (0.0, face - 0.0195, 0.0))
    bits.append(lever)
    nut = hexagon(0.022, 0.009, "-Y")
    move(nut, (0.0, face - 0.027, 0.0))
    bits.append(nut)
    spindle = cylinder(0.011, inner - face, 8, "Y", 0.0, 0.0)
    move(spindle, (0.0, face, 0.0))
    bits.append(spindle)
    arm = box((0.085, 0.012, 0.03), (-0.03, inner + 0.006, 0.0), 0.004)
    bits.append(arm)
    whole = join(*bits)
    move(whole, matrix=turned)
    return whole


def steel_leaf(at):
    owner = part("steel_leaf", at)
    jamb = PIN_ASIDE
    face, back, inner = 0.015, 0.023, 0.045
    white = []
    outline = rounded(jamb - 0.025, 0.012, jamb + WIDE + 0.025, HIGH + 0.025, 0.11)
    white.append(move(prism(outline, back - face, "-Y"), (0.0, (face + back) / 2, 0.0)))
    white.append(band(rounded(jamb + 0.03, 0.067, jamb + WIDE - 0.03, HIGH - 0.03, 0.07),
                      rounded(jamb - 0.01, 0.027, jamb + WIDE + 0.01, HIGH + 0.01, 0.095), back, inner, closed=True))
    white.append(box((0.84, 0.014, 0.66), (jamb + WIDE / 2, face, 0.52), 0.006))
    white.append(box((0.84, 0.014, 0.84), (jamb + WIDE / 2, face, 1.50), 0.006))
    edge = rounded(jamb + 0.005, 0.042, jamb + WIDE - 0.005, HIGH - 0.005, 0.085, 3)
    for index, (x, z) in enumerate(edge):
        after = edge[(index + 1) % len(edge)]
        span = math.hypot(after[0] - x, after[1] - z)
        for step in range(max(1, round(span / 0.13))):
            share = step / max(1, round(span / 0.13))
            white.append(rivet((x + (after[0] - x) * share, face, z + (after[1] - z) * share), 0.0075))
    mesh(owner, "White", join(*white))

    iron = []
    latch, hinge = jamb + WIDE - 0.035, jamb + 0.06
    for z, angle in ((0.42, 135), (1.05, 135), (1.68, 135)):
        iron.append(dog(latch, z, angle, face, inner))
    for z, angle in ((0.72, 45), (1.38, 45)):
        iron.append(dog(hinge, z, angle, face, inner))
    iron.append(dog(jamb + WIDE / 2 + 0.2, HIGH - 0.03, 45, face, inner))
    grip_x = jamb + WIDE - 0.2
    grip = [(grip_x, face, 1.22), (grip_x, face - 0.036, 1.22), (grip_x, face - 0.048, 1.232),
            (grip_x, face - 0.048, 1.348), (grip_x, face - 0.036, 1.36), (grip_x, face, 1.36)]
    iron.append(tube(grip, 0.008, 8))
    for z in (0.38, 1.72):
        iron.append(move(cylinder(0.017, 0.11, 12, "Z", 0.002, -0.055), (0.0, 0.0, z)))
        iron.append(box((0.35, 0.008, 0.055), (0.185, face - 0.004, z), 0.003))
        iron.append(box((0.024, 0.026, 0.055), (0.012, 0.006, z), 0.003))
        for along in (0.10, 0.20, 0.30):
            iron.append(rivet((along, face - 0.008, z), 0.007))
    mesh(owner, "Iron", join(*iron))

    # The fixed light in its upper panel: a brass rim bolted over a thick glass.
    light = Vector((jamb + WIDE / 2, face - 0.007, 1.50))
    rim = lathe([(0.088, 0.0), (0.128, 0.0), (0.128, 0.008), (0.122, 0.013), (0.104, 0.015),
                 (0.094, 0.010), (0.088, 0.004), (0.088, 0.0)], 32, "-Y")
    bolts = [rivet((0.112 * math.cos(math.radians(30 + 60 * step)), -0.013, 0.112 * math.sin(math.radians(30 + 60 * step))), 0.006)
             for step in range(6)]
    mesh(owner, "Brass", move(join(rim, *bolts), light))
    mesh(owner, "Dark", move(lathe([(0.0, 0.004), (0.09, 0.004)], 32, "-Y"), light))
    return owner


def steel_hinge(at):
    owner = part("steel_hinge", at)
    iron = []
    for z in (-0.071, 0.071):
        iron.append(move(cylinder(0.017, 0.03, 12, "Z", 0.002, -0.015), (0.0, 0.0, z)))
        iron.append(box((0.03, PIN_OUT - 0.012, 0.022), (0.0, (PIN_OUT - 0.008) / 2 + 0.006, z), 0.003))
    iron.append(box((0.07, 0.008, 0.2), (0.0, PIN_OUT - 0.012, 0.0), 0.003))
    for z in (-0.045, 0.045):
        iron.append(rivet((0.0, PIN_OUT - 0.016, z), 0.006))
    iron.append(move(lathe([(0.011, 0.0), (0.009, 0.006), (0.0, 0.009)], 8, "Z"), (0.0, 0.0, 0.086)))
    mesh(owner, "Iron", join(*iron))
    return owner


def corner_lines(radius, tail, offset):
    """The line round an upper corner, offset outward: up the jamb, round, along the head."""
    line = [(-offset, -tail)]
    for step in range(9):
        angle = math.radians(180 - 90 * step / 8)
        line.append((radius + (radius + offset) * math.cos(angle), -radius + (radius + offset) * math.sin(angle)))
    line.append((tail, offset))
    return line


def steel_frame_corner(at):
    owner = part("steel_frame_corner", at)
    radius = 0.11
    plate = band(corner_lines(radius, CORNER, 0.0), corner_lines(radius, CORNER, BAND), 0.0, -0.008)
    lip = band(corner_lines(radius, CORNER, 0.0), corner_lines(radius, CORNER, LIP), -0.008, -PROUD)
    rivets = [rivet((-0.034, -0.008, -0.185)), rivet((0.185, -0.008, 0.034))]
    for angle in (180, 135, 90):
        turn_ = math.radians(angle)
        rivets.append(rivet((radius + (radius + 0.034) * math.cos(turn_), -0.008, -radius + (radius + 0.034) * math.sin(turn_))))
    mesh(owner, "White", join(plate, lip, *rivets))
    return owner


def steel_frame_bar(at):
    owner = part("steel_frame_bar", at)
    plate = box((BAND, 0.008, BAR), (-BAND / 2, -0.004, BAR / 2))
    lip = box((LIP, PROUD - 0.008, BAR), (-LIP / 2, -(PROUD + 0.008) / 2, BAR / 2))
    mesh(owner, "White", join(plate, lip, rivet((-0.034, -0.008, BAR / 2))))
    return owner


def steel_sill(at):
    owner = part("steel_sill", at)
    section = [(0.0, 0.03), (0.0, -0.05), (-0.004, -0.05), (-0.014, -0.04), (-0.014, 0.03)]
    mesh(owner, "Iron", move(prism(section, 1.0, "X"), (0.5, 0.0, 0.0)))
    return owner


def wt_leaf(at):
    owner = part("wt_leaf", at)
    long = WIDE + 0.08
    iron = [box((long, 0.012, HIGH), (long / 2, 0.0, HIGH / 2))]
    iron.append(box((0.022, 0.052, HIGH), (0.011, 0.0, HIGH / 2), 0.007))
    for side in (-1, 1):
        y = side * 0.014
        for x in (0.07, long - 0.04):
            iron.append(box((0.07, 0.016, HIGH), (x, y, HIGH / 2), 0.003))
        for z in (0.05, 0.55, 1.05, 1.55, HIGH - 0.05):
            iron.append(box((long - 0.18, 0.016, 0.06), (long / 2 + 0.015, y, z), 0.003))
            iron.append(box((long - 0.18, 0.012, 0.012), (long / 2 + 0.015, side * 0.024, z + 0.024), 0.002))
            for step in range(7):
                iron.append(rivet((0.19 + step * 0.14, side * 0.022, z - 0.008), 0.008, "-Y" if side < 0 else "Y"))
        for z in (0.3, 0.8, 1.3, 1.8):
            iron.append(rivet((0.07, side * 0.022, z), 0.008, "-Y" if side < 0 else "Y"))
    mesh(owner, "Iron", join(*iron))
    return owner


def wood_leaf(at):
    owner = part("wood_leaf", at)
    face, thick = WOOD_PIN_OUT, 0.04
    mid = face + thick / 2
    x0, x1, z0, z1 = 0.004, WIDE - 0.004, 0.008, HIGH - 0.006
    stile, muntin = 0.115, 0.085
    rails = [(z0, 0.23), (0.86, 1.02), (1.52, 1.62), (z1 - 0.12, z1)]
    upright, level = [], []
    for low, high in ((x0, x0 + stile), (x1 - stile, x1)):
        upright.append(box((high - low, thick, z1 - z0), ((low + high) / 2, mid, (z0 + z1) / 2), 0.004, 1))
    for low, high in rails:
        level.append(box((x1 - x0 - 2 * stile, thick, high - low), ((x0 + x1) / 2, mid, (low + high) / 2), 0.004, 1))
    middle = (x0 + x1) / 2
    for (_, low), (high, _) in zip(rails, rails[1:]):
        upright.append(box((muntin, thick, high - low), (middle, mid, (low + high) / 2), 0.004, 1))
        for left, right in ((x0 + stile, middle - muntin / 2), (middle + muntin / 2, x1 - stile)):
            centre = ((left + right) / 2, mid, (low + high) / 2)
            upright.append(box((right - left, 0.012, high - low), centre))
            upright.append(box((right - left - 0.07, 0.028, high - low - 0.07), centre, 0.009, 1))
    wood = join(box_uv(join(*upright)), box_uv(join(*level), across=True))
    mesh(owner, "Wood", wood, uv=False)

    brass = []
    for side, y in ((-1, face), (1, face + thick)):
        way = "-Y" if side < 0 else "Y"
        knob = lathe([(0.0, 0.0), (0.031, 0.0), (0.033, 0.002), (0.031, 0.005), (0.017, 0.008), (0.010, 0.014),
                      (0.010, 0.032), (0.016, 0.038), (0.026, 0.046), (0.029, 0.054), (0.026, 0.062),
                      (0.016, 0.068), (0.0, 0.070)], 12, way)
        brass.append(move(knob, (x1 - 0.058, y, 1.0)))
        plate = box((0.024, 0.003, 0.058), (x1 - 0.058, y + side * 0.0015, 0.88), 0.001)
        brass.append(plate)
    for z in (0.25, 1.05, 1.85):
        brass.append(move(cylinder(0.0085, 0.1, 10, "Z", 0.001, -0.05), (0.0, 0.0, z)))
        brass.append(box((0.016, 0.004, 0.1), (0.008, 0.007, z)))
        for end in (-0.054, 0.054):
            brass.append(move(lathe([(0.0, -0.005), (0.006, -0.002), (0.006, 0.002), (0.0, 0.005)], 8, "Z"), (0.0, 0.0, z + end)))
    mesh(owner, "Brass", join(*brass))
    return owner


def wood_frame_bar(at):
    owner = part("wood_frame_bar", at)
    section = [(0.0, 0.0), (0.0, -0.014), (-0.006, -0.020), (-0.016, -0.020), (-0.022, -0.014), (-0.050, -0.014),
               (-0.058, -0.022), (-0.069, -0.022), (-CASING, -0.016), (-CASING, 0.0)]
    mesh(owner, "Wood", move(prism(section, 1.0, "Z"), (0.0, 0.0, 0.5)))
    return owner


def wood_frame_block(at):
    owner = part("wood_frame_block", at)
    block = box((0.082, 0.027, 0.082), (-0.039, -0.0135, 0.039), 0.003, 1)
    rose = lathe([(0.031, 0.0), (0.031, 0.003), (0.026, 0.006), (0.020, 0.003), (0.014, 0.007), (0.007, 0.008), (0.0, 0.010)], 12, "-Y")
    mesh(owner, "Wood", join(block, move(rose, (-0.039, -0.027, 0.039))))
    return owner


def wood_lining(at):
    owner = part("wood_lining", at)
    mesh(owner, "Wood", box((0.012, 1.0, 1.0), (0.006, 0.5, 0.5)))
    return owner


def wood_sill(at):
    owner = part("wood_sill", at)
    section = [(0.0, 0.03), (0.0, -0.03), (-0.004, -0.03), (-0.012, -0.02), (-0.012, 0.03)]
    mesh(owner, "Brass", move(prism(section, 1.0, "X"), (0.5, 0.0, 0.0)))
    return owner


def wood_transom(at):
    owner = part("wood_transom", at)
    mesh(owner, "Wood", box((1.0, 0.03, 1.0), (0.5, 0.035, 0.5)))
    return owner


def assembled(at, wall_thick=0.2):
    """Both doorways put together as the game does it, to look at: steel from outside with its leaf shut, wood with its leaf open."""
    wall = bpy.data.meshes.new("wall")
    gathered = join(box((0.9, wall_thick, 2.6), (-0.45, wall_thick / 2, 1.3)), box((0.9, wall_thick, 2.6), (WIDE + 0.45, wall_thick / 2, 1.3)),
                    box((WIDE, wall_thick, 0.5), (WIDE / 2, wall_thick / 2, 2.35)))
    gathered.to_mesh(wall)
    for index, kind in enumerate(("steel", "wood")):
        origin = Vector(at) + Vector((index * 3.4, 0.0, 0.0))
        shown = bpy.data.objects.new("preview wall " + kind, wall)
        shown.location = origin
        wall.materials.append(finish("White")) if index == 0 else None
        bpy.context.scene.collection.objects.link(shown)
        here = Matrix.Translation(origin)
        mirror = Matrix.Scale(-1.0, 4, (1, 0, 0))
        if kind == "steel":
            run = HIGH - CORNER
            count = round(run / BAR)
            for step in range(count):
                stretch = Matrix.Diagonal((1, 1, run / count / BAR, 1))
                preview(PARTS["steel_frame_bar"], here @ Matrix.Translation((0, 0, step * run / count)) @ stretch)
                preview(PARTS["steel_frame_bar"], here @ Matrix.Translation((WIDE, 0, step * run / count)) @ mirror @ stretch)
            preview(PARTS["steel_frame_corner"], here @ Matrix.Translation((0, 0, HIGH)))
            preview(PARTS["steel_frame_corner"], here @ Matrix.Translation((WIDE, 0, HIGH)) @ mirror)
            head = WIDE - 2 * CORNER
            pieces = round(head / BAR)
            for step in range(pieces):
                stretch = Matrix.Diagonal((1, 1, head / pieces / BAR, 1))
                preview(PARTS["steel_frame_bar"], here @ Matrix.Translation((CORNER + step * head / pieces, 0, HIGH))
                        @ Matrix.Rotation(math.pi / 2, 4, "Y") @ stretch)
            preview(PARTS["steel_sill"], here @ Matrix.Diagonal((WIDE, 1, 1, 1)))
            pin = here @ Matrix.Translation((-PIN_ASIDE, -PIN_OUT, 0))
            preview(PARTS["steel_leaf"], pin @ Matrix.Rotation(math.radians(-35 if index == 0 else 0), 4, "Z"))
            for z in (0.38, 1.72):
                preview(PARTS["steel_hinge"], pin @ Matrix.Translation((0, 0, z)))
        else:
            for x, flip in ((0.0, Matrix.Identity(4)), (WIDE, mirror)):
                preview(PARTS["wood_frame_bar"], here @ Matrix.Translation((x, 0, 0)) @ flip @ Matrix.Diagonal((1, 1, HIGH, 1)))
                preview(PARTS["wood_frame_block"], here @ Matrix.Translation((x, 0, HIGH)) @ flip)
                preview(PARTS["wood_lining"], here @ Matrix.Translation((x, 0, 0)) @ flip @ Matrix.Diagonal((1, wall_thick, HIGH, 1)))
            preview(PARTS["wood_frame_bar"], here @ Matrix.Translation((0, 0, HIGH)) @ Matrix.Rotation(math.pi / 2, 4, "Y")
                    @ Matrix.Scale(-1.0, 4, (1, 0, 0)) @ Matrix.Diagonal((1, 1, WIDE, 1)))
            preview(PARTS["wood_sill"], here @ Matrix.Diagonal((WIDE, 1, 1, 1)))
            preview(PARTS["wood_leaf"], here @ Matrix.Translation((0, -WOOD_PIN_OUT, 0)) @ Matrix.Rotation(math.radians(-70), 4, "Z"))


clear()
stage()
PARTS = {}
makers = (steel_leaf, steel_hinge, steel_frame_corner, steel_frame_bar, steel_sill, wt_leaf,
          wood_leaf, wood_frame_bar, wood_frame_block, wood_lining, wood_sill, wood_transom)
for index, make in enumerate(makers):
    made = make((index * 1.6, 3.0, 0.0))
    PARTS[made.name] = made
assembled((0.0, 0.0, 0.0))
print(triangles())
