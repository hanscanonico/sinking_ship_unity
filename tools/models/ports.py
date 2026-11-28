"""Her portholes and deckhouse windows, built in the live Blender: exec this file there (it reads kit.py beside it).

Fittings on a wall or on her shell where her data has a porthole or a window
(Assets/Game/PortFittings.cs): no hole is cut for them, and their glass is a dark pane.
Each part's pivot is the middle of its glass on the face it stands on; it stands out toward -Y.

  porthole_outer  what shows on her side: a brass rim bolted round a glass GLASS across,
                  and the rigol over it that turns the water running down her plating.
  porthole_inner  what shows in a cabin: the brass frame bolted to her side, the glazed
                  ring hinged in it and held by two swing bolts with wing nuts, and the
                  iron deadlight hooked up over it.
  window_frame    a deckhouse window WIDE by HIGH: a brass frame with rounded corners,
                  bolted on, round its pane. The same part on both faces of the wall.
"""

import math
import os

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

GLASS = 0.32
WIDE, HIGH = 0.55, 0.60


def ring(profile, segments=28):
    """A profile turned about -Y into a ring: closed on itself."""
    return lathe(profile + [profile[0]], segments, "-Y")


def porthole_outer(at):
    owner = part("porthole_outer", at)
    rim = ring([(0.158, 0.0), (0.206, 0.0), (0.206, 0.006), (0.199, 0.011), (0.181, 0.013), (0.169, 0.010), (0.160, 0.004)])
    bolts = [rivet((0.190 * math.cos(math.radians(22.5 + 45 * step)), -0.012, 0.190 * math.sin(math.radians(22.5 + 45 * step))), 0.007)
             for step in range(8)]
    mesh(owner, "Brass", join(rim, *bolts))
    mesh(owner, "Dark", lathe([(0.0, 0.004), (0.160, 0.004)], 28, "-Y"))
    brow = tube([(point.x, -0.006, point.z) for point in arc((0, 0, 0), 0.238, 18, 162, 14, "XZ")], 0.009, 6)
    mesh(owner, "Iron", brow)
    return owner


def porthole_inner(at):
    owner = part("porthole_inner", at)
    brass = [ring([(0.166, 0.0), (0.236, 0.0), (0.236, 0.010), (0.228, 0.018), (0.196, 0.020), (0.188, 0.016), (0.166, 0.016)], 28)]
    brass += [rivet((0.214 * math.cos(math.radians(30 + 60 * step)), -0.018, 0.214 * math.sin(math.radians(30 + 60 * step))), 0.008)
              for step in range(6)]
    # The glazed ring that swings in the frame.
    brass.append(ring([(0.150, 0.016), (0.186, 0.016), (0.186, 0.036), (0.180, 0.042), (0.160, 0.042), (0.150, 0.034)], 28))
    # Its hinge, to the left: two lugs on the frame, one on the ring, a pin through them.
    brass.append(move(cylinder(0.008, 0.11, 8, "Z", 0.001, -0.055), (-0.212, -0.034, 0.0)))
    for height in (-0.04, 0.04):
        brass.append(box((0.03, 0.03, 0.022), (-0.212, -0.022, height), 0.003))
    brass.append(box((0.045, 0.014, 0.03), (-0.195, -0.034, 0.0), 0.003))
    # Two swing bolts to the right, each with its wing nut.
    for angle in (38, -38):
        turn_ = Matrix.Rotation(math.radians(-angle), 4, "Y")
        bolt = join(box((0.05, 0.016, 0.022), (0.215, -0.022, 0.0), 0.003),
                    move(cylinder(0.006, 0.05, 8, "-Y", 0.0, 0.0), (0.198, -0.012, 0.0)),
                    box((0.012, 0.012, 0.05), (0.198, -0.058, 0.0), 0.004),
                    move(cylinder(0.011, 0.012, 8, "-Y", 0.002, 0.0), (0.198, -0.046, 0.0)))
        brass.append(move(bolt, matrix=turn_))
    mesh(owner, "Brass", join(*brass))
    mesh(owner, "Dark", lathe([(0.0, 0.030), (0.151, 0.030)], 28, "-Y"))

    # The deadlight, swung up on its hinge over the port and hooked there.
    lid = join(lathe([(0.0, 0.0), (0.176, 0.0), (0.180, 0.004), (0.180, 0.012), (0.170, 0.016), (0.0, 0.016)], 24, "-Y"),
               box((0.03, 0.012, 0.30), (0.0, -0.020, 0.0), 0.003),
               box((0.30, 0.012, 0.03), (0.0, -0.020, 0.0), 0.003))
    move(lid, (0.0, -0.030, 0.236 + 0.182))
    hinge = join(box((0.07, 0.03, 0.026), (0.0, -0.018, 0.236), 0.003), move(cylinder(0.008, 0.09, 8, "X", 0.001, -0.045), (0.0, -0.034, 0.238)))
    hook = tube([(0.0, -0.004, 0.650), (0.0, -0.058, 0.650), (0.0, -0.058, 0.600)], 0.005, 6)
    mesh(owner, "White", join(lid, hinge, hook))
    return owner


def window_frame(at):
    owner = part("window_frame", at)
    half_w, half_h = WIDE / 2, HIGH / 2
    inner = rounded(-half_w, -half_h, half_w, half_h, 0.07)
    outer = rounded(-half_w - 0.055, -half_h - 0.055, half_w + 0.055, half_h + 0.055, 0.115)
    bead = rounded(-half_w - 0.018, -half_h - 0.018, half_w + 0.018, half_h + 0.018, 0.085)
    brass = [band(inner, outer, 0.0, -0.010, closed=True), band(inner, bead, -0.010, -0.020, closed=True)]
    edge = rounded(-half_w - 0.037, -half_h - 0.037, half_w + 0.037, half_h + 0.037, 0.10, 2)
    for index, (x, z) in enumerate(edge):
        after = edge[(index + 1) % len(edge)]
        span = math.hypot(after[0] - x, after[1] - z)
        count = max(1, round(span / 0.16))
        for step in range(count):
            brass.append(rivet((x + (after[0] - x) * step / count, -0.010, z + (after[1] - z) * step / count), 0.007))
    mesh(owner, "Brass", join(*brass))
    mesh(owner, "Dark", move(prism(inner, 0.002, "-Y"), (0.0, -0.005, 0.0)))
    return owner


clear()
stage()
PARTS = {}
for index, make in enumerate((porthole_outer, porthole_inner, window_frame)):
    made = make((index * 1.0, 0.0, 1.2))
    PARTS[made.name] = made
wall = bpy.data.meshes.new("preview wall")
plate = box((3.4, 0.1, 2.4), (1.0, 0.05, 1.2))
plate.to_mesh(wall)
shown = bpy.data.objects.new("preview wall", wall)
wall.materials.append(finish("White"))
bpy.context.scene.collection.objects.link(shown)
print(triangles())
