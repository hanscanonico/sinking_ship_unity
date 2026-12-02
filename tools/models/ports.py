"""Her portholes and deckhouse windows, built in the live Blender: exec this file there (it reads kit.py beside it).

Fittings on a wall or on her shell where her data has a porthole or a window
(Assets/Game/PortFittings.cs): no hole is cut for them, and their glass is a dark pane.
Each part's pivot is the middle of its glass on the face it stands on; it stands out toward -Y.

  porthole_outer  what shows on her side: a brass rim bolted round a glass GLASS across,
                  and the rigol over it that turns the water running down her plating.
  porthole_inner  what shows in a cabin: the brass frame bolted to her side, the glazed
                  ring hinged in it and held by two swing bolts with wing nuts, and the
                  brass deadlight hooked up over it (#234: in white paint, a pale disc floating
                  over each port on a saloon's panelling).
  window_frame    a deckhouse window WIDE by HIGH: a brass frame with rounded corners,
                  bolted on, round its pane. The same part on both faces of the wall.

And each pane broken, as the sinking breaks it (Assets/Game/BrokenGlass.cs): a part set
over its fitting at the same place, shown once the pane gives way — the dark of the bore
over the pane, and jagged shards of glass left standing round its rim.

  porthole_inner_broken  over porthole_inner's glazed ring.
  porthole_outer_broken  over porthole_outer's glass.
  window_broken          over window_frame's pane, inside its frame.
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
    brass = [ring([(0.166, 0.0), (0.236, 0.0), (0.236, 0.010), (0.228, 0.018), (0.196, 0.020), (0.188, 0.016), (0.166, 0.016)], 24)]
    brass += [rivet((0.214 * math.cos(math.radians(30 + 60 * step)), -0.018, 0.214 * math.sin(math.radians(30 + 60 * step))), 0.008)
              for step in range(6)]
    # The glazed ring that swings in the frame.
    brass.append(ring([(0.150, 0.016), (0.186, 0.016), (0.186, 0.036), (0.180, 0.042), (0.160, 0.042), (0.150, 0.034)], 24))
    # Its hinge, to the left: two lugs on the frame, one on the ring, a pin through them.
    brass.append(move(cylinder(0.008, 0.11, 8, "Z", 0.001, -0.055), (-0.212, -0.034, 0.0)))
    for height in (-0.04, 0.04):
        brass.append(box((0.03, 0.03, 0.022), (-0.212, -0.022, height)))
    brass.append(box((0.045, 0.014, 0.03), (-0.195, -0.034, 0.0)))
    # Two swing bolts to the right, each with its wing nut.
    for angle in (38, -38):
        turn_ = Matrix.Rotation(math.radians(-angle), 4, "Y")
        bolt = join(box((0.05, 0.016, 0.022), (0.215, -0.022, 0.0)),
                    move(cylinder(0.006, 0.05, 6, "-Y", 0.0, 0.0), (0.198, -0.012, 0.0)),
                    box((0.012, 0.012, 0.05), (0.198, -0.058, 0.0), 0.004, 1),
                    move(cylinder(0.011, 0.012, 8, "-Y", 0.002, 0.0), (0.198, -0.046, 0.0)))
        brass.append(move(bolt, matrix=turn_))
    mesh(owner, "Dark", lathe([(0.0, 0.030), (0.151, 0.030)], 28, "-Y"))

    # The deadlight, swung up on its hinge over the port and hooked there: a cast disc dished
    # out toward the room, a boss in its middle where the dog bears when it is closed. No
    # flat face on it: a cross of flat ribs over it mirrored one bright texel of the room's
    # probe and glowed as a lit "+" (#278).
    lid = lathe([(0.0, 0.0), (0.176, 0.0), (0.180, 0.004), (0.180, 0.012), (0.172, 0.016), (0.140, 0.020),
                 (0.100, 0.023), (0.060, 0.025), (0.034, 0.026), (0.030, 0.030), (0.024, 0.036),
                 (0.014, 0.040), (0.0, 0.041)], 24, "-Y")
    move(lid, (0.0, -0.030, 0.236 + 0.182))
    hinge = join(box((0.07, 0.03, 0.026), (0.0, -0.018, 0.236)), move(cylinder(0.008, 0.09, 8, "X", 0.001, -0.045), (0.0, -0.034, 0.238)))
    hook = tube([(0.0, -0.004, 0.650), (0.0, -0.058, 0.650), (0.0, -0.058, 0.600)], 0.005, 6)
    brass_lid = [lid, hinge, hook]
    mesh(owner, "Brass", join(*brass, *brass_lid))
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


# A broken pane: how many shards stand round its rim, and how far in toward its middle each
# reaches, as a share of the way, at least and at most; how thick a shard is.
SHARDS = 8
REACH = (0.12, 0.40)
SHARD_THICK = 0.004


def spread(index, scale):
    """A share 0..1 for a shard, the same every time: so many golden turns along."""
    return math.fmod(index * 0.618034 * scale + 0.13 * scale, 1.0)


def shard(points, depth):
    """A shard of glass: its outline of (x, z) points drawn out SHARD_THICK about a depth toward -Y."""
    return move(prism(points, SHARD_THICK, "-Y"), (0.0, -depth, 0.0))


def round_broken(name, at, radius, depth):
    """A round pane broken at a depth over its glass: the bore's dark, and shards round its rim."""
    owner = part(name, at)
    mesh(owner, "Bore", lathe([(0.0, depth), (radius, depth)], 28, "-Y"))
    shards = []
    for index in range(SHARDS):
        middle = 2 * math.pi * (index + 0.37 * (index % 3)) / SHARDS
        width = math.pi / SHARDS * (0.35 + 0.35 * spread(index, 3.0))
        reach = REACH[0] + (REACH[1] - REACH[0]) * spread(index, 1.0)
        tip = middle + width * (spread(index, 2.0) - 0.5)
        notch = middle + width * 0.55 * (1.0 if index % 2 else -1.0)

        def on(angle, out):
            return (out * math.cos(angle), out * math.sin(angle))

        outline = [on(middle - width, radius), on(middle - width * 0.3, radius), on(middle + width * 0.4, radius),
                   on(middle + width, radius), on(notch, radius * (1.0 - reach * 0.45)), on(tip, radius * (1.0 - reach))]
        if index % 2 == 0:
            outline = outline[:3] + outline[3:4] + [outline[5], outline[4]]
        shards.append(shard(outline, depth + 0.002))
    mesh(owner, "Shard", join(*shards))
    return owner


def window_broken(at):
    """window_frame's pane broken: the bore's dark inside its frame, shards along its edges and in its corners."""
    owner = part("window_broken", at)
    half_w, half_h = WIDE / 2, HIGH / 2
    inner = rounded(-half_w, -half_h, half_w, half_h, 0.07)
    mesh(owner, "Bore", move(prism(inner, 0.001, "-Y"), (0.0, -0.0065, 0.0)))
    shards = []
    for index in range(SHARDS + 3):
        edge = index % 4
        along = -0.85 + 1.7 * spread(index, 1.0)
        reach = REACH[0] + (REACH[1] - REACH[0]) * spread(index, 2.0)
        width = 0.10 + 0.10 * spread(index, 3.0)
        lean = (spread(index, 5.0) - 0.5) * width
        # Along the bottom edge, then turned to whichever edge it stands on.
        span, deep = (half_w, half_h) if edge < 2 else (half_h, half_w)
        points = [(along - width, 0.0), (along - width * 0.2, 0.0), (along + width, 0.0),
                  (along + width * 0.5 + lean, reach * 0.4), (along + lean, reach)]
        outline = []
        for a, b in points:
            x, depth_in = a * span, b * deep
            if edge == 0:
                outline.append((x, -half_h + depth_in))
            elif edge == 1:
                outline.append((-x, half_h - depth_in))
            elif edge == 2:
                outline.append((-half_w + depth_in, -x))
            else:
                outline.append((half_w - depth_in, x))
        # Kept inside the frame's rounded corners.
        outline = [(max(-half_w + 0.004, min(half_w - 0.004, x)), max(-half_h + 0.004, min(half_h - 0.004, z))) for x, z in outline]
        shards.append(shard(outline, 0.0085))
    mesh(owner, "Shard", join(*shards))
    return owner


clear()
stage()
PARTS = {}
for index, make in enumerate((porthole_outer, porthole_inner, window_frame)):
    made = make((index * 1.0, 0.0, 1.2))
    PARTS[made.name] = made
PARTS["porthole_outer_broken"] = round_broken("porthole_outer_broken", (0.0, 0.0, 0.5), 0.160, 0.005)
PARTS["porthole_inner_broken"] = round_broken("porthole_inner_broken", (1.0, 0.0, 0.5), 0.151, 0.031)
PARTS["window_broken"] = window_broken((2.0, 0.0, 0.5))
for name, place in (("porthole_outer", 0.0), ("porthole_inner", 1.0), ("window_frame", 2.0)):
    preview(PARTS[name], Matrix.Translation((place, 0.0, 0.5)), "preview " + name)
wall = bpy.data.meshes.new("preview wall")
plate = box((3.4, 0.1, 2.4), (1.0, 0.05, 1.2))
plate.to_mesh(wall)
shown = bpy.data.objects.new("preview wall", wall)
wall.materials.append(finish("White"))
bpy.context.scene.collection.objects.link(shown)
print(triangles())
